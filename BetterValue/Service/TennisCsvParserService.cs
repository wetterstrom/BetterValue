using BetterValue.Models;
using Microsoft.AspNetCore.Components.Forms;
using System.Globalization;

namespace BetterValue.Service;

public class TennisCsvParserService
{
    private sealed class RawTennisMatch
    {
        public DateTime Date { get; init; }
        public int MatchNum { get; init; }
        public string Surface { get; init; } = "Hard";
        public string Winner { get; init; } = "";
        public string Loser { get; init; } = "";
        public int WinnerRank { get; init; }
        public int LoserRank { get; init; }
        public int WSvpt { get; init; }
        public int WSvWon { get; init; }
        public int LSvpt { get; init; }
        public int LSvWon { get; init; }

        public double PreEloW { get; set; }
        public double PreEloL { get; set; }
    }

    public async Task<(List<TennisPlayerStats> Players, TennisTourAverages TourAverages, int MatchCount)> ParseFilesAsync(
        IReadOnlyList<IBrowserFile> files)
    {
        var rawMatches = new List<RawTennisMatch>();

        foreach (var file in files)
        {
            using var stream = file.OpenReadStream(maxAllowedSize: 30 * 1024 * 1024);
            using var reader = new StreamReader(stream);

            var headerLine = await reader.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(headerLine)) continue;

            headerLine = headerLine.TrimStart('\uFEFF');
            var headers = SplitCsvLine(headerLine);

            int Col(string name) => headers.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));

            int dateCol = Col("tourney_date");
            int matchNumCol = Col("match_num");
            int surfaceCol = Col("surface");
            int wNameCol = Col("winner_name");
            int lNameCol = Col("loser_name");
            int wRankCol = Col("winner_rank");
            int lRankCol = Col("loser_rank");
            int wSvptCol = Col("w_svpt");
            int w1stWonCol = Col("w_1stWon");
            int w2ndWonCol = Col("w_2ndWon");
            int lSvptCol = Col("l_svpt");
            int l1stWonCol = Col("l_1stWon");
            int l2ndWonCol = Col("l_2ndWon");

            if (wNameCol < 0 || lNameCol < 0 || wSvptCol < 0 || lSvptCol < 0)
                throw new InvalidOperationException("Filen saknar TennisMyLife-kolumner (winner_name, loser_name, w_svpt, l_svpt).");

            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var cols = SplitCsvLine(line);

                string winner = GetStr(cols, wNameCol);
                string loser = GetStr(cols, lNameCol);
                if (string.IsNullOrEmpty(winner) || string.IsNullOrEmpty(loser))
                    continue;

                rawMatches.Add(new RawTennisMatch
                {
                    Date = ParseDate(GetStr(cols, dateCol)),
                    MatchNum = GetInt(cols, matchNumCol),
                    Surface = NormalizeSurface(GetStr(cols, surfaceCol)),
                    Winner = winner,
                    Loser = loser,
                    WinnerRank = GetInt(cols, wRankCol),
                    LoserRank = GetInt(cols, lRankCol),
                    WSvpt = GetInt(cols, wSvptCol),
                    WSvWon = GetInt(cols, w1stWonCol) + GetInt(cols, w2ndWonCol),
                    LSvpt = GetInt(cols, lSvptCol),
                    LSvWon = GetInt(cols, l1stWonCol) + GetInt(cols, l2ndWonCol)
                });
            }
        }

        // Sortera kronologiskt för korrekt Elo-utveckling
        rawMatches.Sort((a, b) =>
        {
            int c = a.Date.CompareTo(b.Date);
            return c != 0 ? c : a.MatchNum.CompareTo(b.MatchNum);
        });

        var playerMap = new Dictionary<string, TennisPlayerStats>(StringComparer.OrdinalIgnoreCase);
        var surfSvPts = new Dictionary<string, (long Won, long Played)>(StringComparer.OrdinalIgnoreCase);
        long totalSvWon = 0, totalSvPlayed = 0;

        // PASS 1: Kronologisk Elo (Total + Underlag) + toursnitt
        foreach (var m in rawMatches)
        {
            var wPlayer = GetOrCreatePlayer(playerMap, m.Winner, m.WinnerRank);
            var lPlayer = GetOrCreatePlayer(playerMap, m.Loser, m.LoserRank);

            if (m.WinnerRank > 0) wPlayer.LatestRank = m.WinnerRank;
            if (m.LoserRank > 0) lPlayer.LatestRank = m.LoserRank;

            // Spara Elo före matchen för motståndarjustering i Pass 2
            m.PreEloW = wPlayer.OverallElo;
            m.PreEloL = lPlayer.OverallElo;

            // Uppdatera Total-Elo
            double expW = 1.0 / (1.0 + Math.Pow(10.0, (lPlayer.OverallElo - wPlayer.OverallElo) / 400.0));
            double kW = GetKFactor(wPlayer.TotalEloMatches);
            double kL = GetKFactor(lPlayer.TotalEloMatches);

            wPlayer.OverallElo += kW * (1.0 - expW);
            lPlayer.OverallElo -= kL * (1.0 - expW);
            wPlayer.TotalEloMatches++;
            lPlayer.TotalEloMatches++;

            // Uppdatera Underlags-Elo
            double wSurfElo = wPlayer.SurfaceElo.TryGetValue(m.Surface, out var we) ? we : wPlayer.OverallElo;
            double lSurfElo = lPlayer.SurfaceElo.TryGetValue(m.Surface, out var le) ? le : lPlayer.OverallElo;
            int wSurfCnt = wPlayer.GetSurfaceEloMatches(m.Surface);
            int lSurfCnt = lPlayer.GetSurfaceEloMatches(m.Surface);

            double expSurfW = 1.0 / (1.0 + Math.Pow(10.0, (lSurfElo - wSurfElo) / 400.0));
            wPlayer.SurfaceElo[m.Surface] = wSurfElo + GetKFactor(wSurfCnt) * (1.0 - expSurfW);
            lPlayer.SurfaceElo[m.Surface] = lSurfElo - GetKFactor(lSurfCnt) * (1.0 - expSurfW);
            wPlayer.SurfaceEloMatches[m.Surface] = wSurfCnt + 1;
            lPlayer.SurfaceEloMatches[m.Surface] = lSurfCnt + 1;

            if (m.WSvpt > 0 && m.LSvpt > 0)
            {
                totalSvWon += m.WSvWon + m.LSvWon;
                totalSvPlayed += m.WSvpt + m.LSvpt;

                surfSvPts.TryGetValue(m.Surface, out var agg);
                surfSvPts[m.Surface] = (agg.Won + m.WSvWon + m.LSvWon, agg.Played + m.WSvpt + m.LSvpt);
            }
        }

        double avgElo = playerMap.Values.Any(p => p.TotalEloMatches >= 3)
            ? playerMap.Values.Where(p => p.TotalEloMatches >= 3).Average(p => p.OverallElo)
            : 1500.0;

        var tourAvg = new TennisTourAverages
        {
            OverallServeWinPct = totalSvPlayed > 0 ? (double)totalSvWon / totalSvPlayed : 0.630,
            AverageElo = avgElo
        };

        foreach (var kvp in surfSvPts)
        {
            if (kvp.Value.Played > 0)
                tourAvg.ServeWinPctBySurface[kvp.Key] = (double)kvp.Value.Won / kvp.Value.Played;
        }

        // PASS 2: Tidsviktad, underlagsjusterad & motståndarjusterad Serve/Retur
        DateTime latestDate = rawMatches.Count > 0 ? rawMatches[^1].Date : DateTime.Today;
        int statsMatchCount = 0;

        foreach (var m in rawMatches)
        {
            var wPlayer = playerMap[m.Winner];
            var lPlayer = playerMap[m.Loser];

            // Registrera snittranking på motståndare även om servestatistik saknas
            RecordOpponentRank(wPlayer, m.Surface, m.LoserRank);
            RecordOpponentRank(lPlayer, m.Surface, m.WinnerRank);

            if (m.WSvpt <= 0 || m.LSvpt <= 0)
                continue;

            statsMatchCount++;

            // Halveringstid 180 dagar (färsk form väger tyngre än fjolårsmatcher)
            double daysAgo = Math.Max(0, (latestDate - m.Date).TotalDays);
            double weight = Math.Pow(0.5, daysAgo / 180.0);

            double muSurf = tourAvg.GetSurfaceServeAvg(m.Surface);

            // Motståndarjustering utifrån motståndarens Elo vid matchtillfället
            double oppStrengthForW = Math.Clamp((m.PreEloL - avgElo) * 0.00022, -0.08, 0.08);
            double oppStrengthForL = Math.Clamp((m.PreEloW - avgElo) * 0.00022, -0.08, 0.08);

            double expWServe = muSurf - oppStrengthForW;
            double expWReturn = (1.0 - muSurf) - oppStrengthForW;
            double expLServe = muSurf - oppStrengthForL;
            double expLReturn = (1.0 - muSurf) - oppStrengthForL;

            AddWeightedServeStats(wPlayer, m.Surface, weight,
                m.WSvpt, m.WSvWon, expWServe,
                m.LSvpt, m.LSvpt - m.LSvWon, expWReturn);

            AddWeightedServeStats(lPlayer, m.Surface, weight,
                m.LSvpt, m.LSvWon, expLServe,
                m.WSvpt, m.WSvpt - m.WSvWon, expLReturn);
        }

        var players = playerMap.Values
            .Where(p => p.TotalEloMatches >= 3)
            .OrderBy(p => p.Name)
            .ToList();

        return (players, tourAvg, statsMatchCount);
    }

    private static TennisPlayerStats GetOrCreatePlayer(Dictionary<string, TennisPlayerStats> map, string name, int rank)
    {
        if (!map.TryGetValue(name, out var player))
        {
            double initialElo = EstimateInitialEloFromRank(rank);
            player = new TennisPlayerStats
            {
                Name = name,
                LatestRank = rank,
                OverallElo = initialElo
            };
            map[name] = player;
        }
        return player;
    }

    private static double EstimateInitialEloFromRank(int rank)
    {
        if (rank <= 0) return 1280.0;
        return Math.Clamp(2150.0 - 300.0 * Math.Log10(rank), 1150.0, 2150.0);
    }

    private static double GetKFactor(int matchesPlayed) =>
        matchesPlayed < 10 ? 38.0 : (matchesPlayed < 30 ? 30.0 : 22.0);

    private static void RecordOpponentRank(TennisPlayerStats player, string surface, int oppRank)
    {
        if (oppRank <= 0) return;
        player.Overall.OpponentRankSum += oppRank;
        player.Overall.RankedOpponentsCount++;

        var surf = player.GetOrCreateSurface(surface);
        surf.OpponentRankSum += oppRank;
        surf.RankedOpponentsCount++;
    }

    private static void AddWeightedServeStats(
        TennisPlayerStats player,
        string surface,
        double weight,
        int svPlayed, int svWon, double expServe,
        int retPlayed, int retWon, double expReturn)
    {
        void Update(SurfaceServeStats s)
        {
            s.Matches++;
            s.WeightedServePlayed += weight * svPlayed;
            s.WeightedServeWon += weight * svWon;
            s.WeightedReturnPlayed += weight * retPlayed;
            s.WeightedReturnWon += weight * retWon;

            // Spara avvikelsen mot just detta underlags & denna motståndares förväntade nivå
            s.WeightedServeDelta += weight * (svWon - svPlayed * expServe);
            s.WeightedReturnDelta += weight * (retWon - retPlayed * expReturn);
        }

        Update(player.Overall);
        Update(player.GetOrCreateSurface(surface));
    }

    private static DateTime ParseDate(string raw)
    {
        string[] formats = ["yyyyMMdd", "yyyy-MM-dd", "dd/MM/yyyy"];
        return DateTime.TryParseExact(raw.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
            ? dt
            : new DateTime(2025, 1, 1);
    }

    private static string NormalizeSurface(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Hard";
        return raw.Trim().ToLowerInvariant() switch
        {
            "clay" => "Clay",
            "grass" => "Grass",
            "carpet" => "Hard",
            _ => "Hard"
        };
    }

    private static string GetStr(List<string> cols, int idx) =>
        idx >= 0 && idx < cols.Count ? cols[idx].Trim() : "";

    private static int GetInt(List<string> cols, int idx)
    {
        var raw = GetStr(cols, idx).Replace(",", ".");
        return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double val)
            ? (int)Math.Round(val)
            : 0;
    }

    private static List<string> SplitCsvLine(string line)
    {
        var result = new List<string>();
        bool inQuotes = false;
        int start = 0;

        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"') inQuotes = !inQuotes;
            else if (line[i] == ',' && !inQuotes)
            {
                result.Add(line[start..i].Trim().Trim('"'));
                start = i + 1;
            }
        }
        result.Add(line[start..].Trim().Trim('"'));
        return result;
    }
}