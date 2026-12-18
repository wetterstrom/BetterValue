using BetterValue.Models;
using System.Net.Http.Json;

namespace BetterValue.Service;

public class OddsApiService
{
    private readonly HttpClient _http;

    // Mappar The Odds API:s fullständiga NHL-namn -> standardkod + ev. MoneyPuck-variant med punkt
    private static readonly Dictionary<string, string[]> NhlTeamMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Anaheim Ducks"] = ["ANA"],
        ["Boston Bruins"] = ["BOS"],
        ["Buffalo Sabres"] = ["BUF"],
        ["Calgary Flames"] = ["CGY"],
        ["Carolina Hurricanes"] = ["CAR"],
        ["Chicago Blackhawks"] = ["CHI"],
        ["Colorado Avalanche"] = ["COL"],
        ["Columbus Blue Jackets"] = ["CBJ"],
        ["Dallas Stars"] = ["DAL"],
        ["Detroit Red Wings"] = ["DET"],
        ["Edmonton Oilers"] = ["EDM"],
        ["Florida Panthers"] = ["FLA"],
        ["Los Angeles Kings"] = ["LAK", "L.A"],
        ["Minnesota Wild"] = ["MIN"],
        ["Montreal Canadiens"] = ["MTL"],
        ["Montréal Canadiens"] = ["MTL"],
        ["Nashville Predators"] = ["NSH"],
        ["New Jersey Devils"] = ["NJD", "N.J"],
        ["New York Islanders"] = ["NYI"],
        ["New York Rangers"] = ["NYR"],
        ["Ottawa Senators"] = ["OTT"],
        ["Philadelphia Flyers"] = ["PHI"],
        ["Pittsburgh Penguins"] = ["PIT"],
        ["San Jose Sharks"] = ["SJS", "S.J"],
        ["Seattle Kraken"] = ["SEA"],
        ["St. Louis Blues"] = ["STL"],
        ["St Louis Blues"] = ["STL"],
        ["Tampa Bay Lightning"] = ["TBL", "T.B"],
        ["Toronto Maple Leafs"] = ["TOR"],
        ["Utah Mammoth"] = ["UTA"],
        ["Utah Hockey Club"] = ["UTA"],
        ["Vancouver Canucks"] = ["VAN"],
        ["Vegas Golden Knights"] = ["VGK"],
        ["Washington Capitals"] = ["WSH"],
        ["Winnipeg Jets"] = ["WPG"]
    };

    // Mappar The Odds API:s fullständiga AHL-namn -> koderna i ahl_teams.csv
    private static readonly Dictionary<string, string[]> AhlTeamMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Abbotsford Canucks"] = ["ABB"],
        ["Bakersfield Condors"] = ["BAK"],
        ["Belleville Senators"] = ["BEL"],
        ["Calgary Wranglers"] = ["CGY"],
        ["Chicago Wolves"] = ["CHI"],
        ["Cleveland Monsters"] = ["CLE"],
        ["Charlotte Checkers"] = ["CLT"],
        ["Colorado Eagles"] = ["COL"],
        ["Coachella Valley Firebirds"] = ["CV"],
        ["Grand Rapids Griffins"] = ["GR"],
        ["Hamilton Hammers"] = ["HAM"],
        ["Hershey Bears"] = ["HER"],
        ["Hartford Wolf Pack"] = ["HFD"],
        ["Henderson Silver Knights"] = ["HSK"],
        ["Iowa Wild"] = ["IA"],
        ["Laval Rocket"] = ["LAV"],
        ["Lehigh Valley Phantoms"] = ["LV"],
        ["Manitoba Moose"] = ["MB"],
        ["Milwaukee Admirals"] = ["MIL"],
        ["Ontario Reign"] = ["ONT"],
        ["Providence Bruins"] = ["PRO"],
        ["Rockford IceHogs"] = ["RFD"],
        ["Rochester Americans"] = ["ROC"],
        ["San Diego Gulls"] = ["SD"],
        ["San Jose Barracuda"] = ["SJ"],
        ["Springfield Thunderbirds"] = ["SPR"],
        ["Syracuse Crunch"] = ["SYR"],
        ["Texas Stars"] = ["TEX"],
        ["Toronto Marlies"] = ["TOR"],
        ["Tucson Roadrunners"] = ["TUC"],
        ["Utica Comets"] = ["UTC"],
        ["Wilkes-Barre/Scranton Penguins"] = ["WBS"],
        ["W-B/Scranton Penguins"] = ["WBS"]
    };

    public OddsApiService(HttpClient http)
    {
        _http = http;
    }

    public async Task<NhlOddsFetchResult> GetUpcomingNhlOddsAsync(
        string apiKey,
        IEnumerable<string> availableMoneyPuckCodes,
        string? preferredBookmakerKey = null,
        string sportKey = "icehockey_nhl")
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Ange din API-nyckel från The Odds API först.");

        var codeSet = new HashSet<string>(availableMoneyPuckCodes, StringComparer.OrdinalIgnoreCase);

        string bookmakersParam = string.IsNullOrWhiteSpace(preferredBookmakerKey)
            ? "unibet_se"
            : preferredBookmakerKey.Trim();

        string url = $"https://api.the-odds-api.com/v4/sports/{Uri.EscapeDataString(sportKey)}/odds" +
                     $"?apiKey={Uri.EscapeDataString(apiKey.Trim())}" +
                     $"&regions=se&bookmakers={Uri.EscapeDataString(bookmakersParam)}" +
                     $"&markets=h2h,totals&oddsFormat=decimal";

        using var response = await _http.GetAsync(url);

        if (!response.IsSuccessStatusCode)
        {
            var errBody = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"The Odds API svarade {(int)response.StatusCode}: {errBody}");
        }

        var events = await response.Content.ReadFromJsonAsync<List<OddsApiEvent>>() ?? [];
        var result = new NhlOddsFetchResult();

        if (response.Headers.TryGetValues("x-requests-remaining", out var remVals) &&
            int.TryParse(remVals.FirstOrDefault(), out int rem))
            result.RequestsRemaining = rem;

        if (response.Headers.TryGetValues("x-requests-used", out var usedVals) &&
            int.TryParse(usedVals.FirstOrDefault(), out int used))
            result.RequestsUsed = used;

        DateTime nowUtc = DateTime.UtcNow;

        foreach (var ev in events.OrderBy(e => e.CommenceTimeUtc))
        {
            // Hoppa över matcher som redan har startat
            if (ev.CommenceTimeUtc < nowUtc.AddMinutes(-5))
                continue;

            var bookmakers = ev.Bookmakers;
            if (bookmakers.Count == 0) continue;

            var fixture = new NhlFixtureOdds
            {
                StartTimeLocal = ev.CommenceTimeUtc.ToLocalTime(),
                HomeTeamFull = ev.HomeTeam,
                AwayTeamFull = ev.AwayTeam,
                HomeCode = ResolveTeamCode(ev.HomeTeam, codeSet, sportKey),
                AwayCode = ResolveTeamCode(ev.AwayTeam, codeSet, sportKey)
            };

            // 1. Separera Moneyline (2 utfall) och 60 min 1X2 (3 utfall inkl. Draw/Tie)
            foreach (var bk in bookmakers)
            {
                var h2h = bk.Markets.FirstOrDefault(m => m.Key == "h2h");
                if (h2h == null) continue;

                var homeOut = h2h.Outcomes.FirstOrDefault(o => o.Name.Equals(ev.HomeTeam, StringComparison.OrdinalIgnoreCase));
                var awayOut = h2h.Outcomes.FirstOrDefault(o => o.Name.Equals(ev.AwayTeam, StringComparison.OrdinalIgnoreCase));
                var drawOut = h2h.Outcomes.FirstOrDefault(o =>
                    o.Name.Equals("Draw", StringComparison.OrdinalIgnoreCase) ||
                    o.Name.Equals("Tie", StringComparison.OrdinalIgnoreCase));

                if (drawOut != null || h2h.Outcomes.Count == 3)
                {
                    if (homeOut != null && homeOut.Price > fixture.Reg1Odds)
                    {
                        fixture.Reg1Odds = homeOut.Price;
                        fixture.Reg1Bookie = bk.Title;
                    }
                    if (drawOut != null && drawOut.Price > fixture.RegXOdds)
                    {
                        fixture.RegXOdds = drawOut.Price;
                        fixture.RegXBookie = bk.Title;
                    }
                    if (awayOut != null && awayOut.Price > fixture.Reg2Odds)
                    {
                        fixture.Reg2Odds = awayOut.Price;
                        fixture.Reg2Bookie = bk.Title;
                    }
                }
                else if (h2h.Outcomes.Count == 2)
                {
                    if (homeOut != null && homeOut.Price > fixture.HomeOdds)
                    {
                        fixture.HomeOdds = homeOut.Price;
                        fixture.HomeBookie = bk.Title;
                    }
                    if (awayOut != null && awayOut.Price > fixture.AwayOdds)
                    {
                        fixture.AwayOdds = awayOut.Price;
                        fixture.AwayBookie = bk.Title;
                    }
                }
            }

            // 2. Konsensuslina för Över/Under
            var totalCandidates = new List<(double Line, double Over, double Under, string Bookie)>();

            foreach (var bk in bookmakers)
            {
                var tot = bk.Markets.FirstOrDefault(m => m.Key == "totals");
                if (tot == null) continue;

                var over = tot.Outcomes.FirstOrDefault(o => o.Name.Equals("Over", StringComparison.OrdinalIgnoreCase) && o.Point.HasValue);
                var under = tot.Outcomes.FirstOrDefault(o => o.Name.Equals("Under", StringComparison.OrdinalIgnoreCase) && o.Point.HasValue);

                if (over != null && under != null && Math.Abs(over.Point!.Value - under.Point!.Value) < 0.01)
                    totalCandidates.Add((over.Point.Value, over.Price, under.Price, bk.Title));
            }

            if (totalCandidates.Count > 0)
            {
                double mainLine = totalCandidates
                    .GroupBy(c => c.Line)
                    .OrderByDescending(g => g.Count())
                    .First().Key;

                fixture.TotalLine = mainLine;
                foreach (var c in totalCandidates.Where(c => Math.Abs(c.Line - mainLine) < 0.01))
                {
                    if (c.Over > fixture.OverOdds)
                    {
                        fixture.OverOdds = c.Over;
                        fixture.OverBookie = c.Bookie;
                    }
                    if (c.Under > fixture.UnderOdds)
                    {
                        fixture.UnderOdds = c.Under;
                        fixture.UnderBookie = c.Bookie;
                    }
                }
            }

            if (fixture.HomeOdds > 1.0 || fixture.Reg1Odds > 1.0 || fixture.OverOdds > 1.0)
                result.Fixtures.Add(fixture);
        }

        return result;
    }

    private static string ResolveTeamCode(string apiTeamName, HashSet<string> loadedCodes, string sportKey)
    {
        var map = sportKey.Equals("icehockey_ahl", StringComparison.OrdinalIgnoreCase)
            ? AhlTeamMap
            : NhlTeamMap;

        if (map.TryGetValue(apiTeamName.Trim(), out var candidates))
        {
            foreach (var c in candidates)
            {
                if (loadedCodes.Contains(c))
                    return c;
            }
            return candidates[0];
        }
        return apiTeamName;
    }
}