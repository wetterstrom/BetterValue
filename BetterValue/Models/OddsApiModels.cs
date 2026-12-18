using System.Text.Json.Serialization;

namespace BetterValue.Models;

// Rå JSON-struktur från The Odds API v4
public class OddsApiEvent
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("commence_time")]
    public DateTime CommenceTimeUtc { get; set; }

    [JsonPropertyName("home_team")]
    public string HomeTeam { get; set; } = "";

    [JsonPropertyName("away_team")]
    public string AwayTeam { get; set; } = "";

    [JsonPropertyName("bookmakers")]
    public List<OddsApiBookmaker> Bookmakers { get; set; } = [];
}

public class OddsApiBookmaker
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = "";

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("markets")]
    public List<OddsApiMarket> Markets { get; set; } = [];
}

public class OddsApiMarket
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = "";

    [JsonPropertyName("outcomes")]
    public List<OddsApiOutcome> Outcomes { get; set; } = [];
}

public class OddsApiOutcome
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("price")]
    public double Price { get; set; }

    [JsonPropertyName("point")]
    public double? Point { get; set; }
}

// Färdigmappad NHL-match för din Hockey-skanner
public class NhlFixtureOdds
{
    public DateTime StartTimeLocal { get; set; }
    public string HomeTeamFull { get; set; } = "";
    public string AwayTeamFull { get; set; } = "";
    public string HomeCode { get; set; } = "";
    public string AwayCode { get; set; } = "";

    // Moneyline (2-vägs, inkl. OT/straffar)
    public double HomeOdds { get; set; }
    public string HomeBookie { get; set; } = "";
    public double AwayOdds { get; set; }
    public string AwayBookie { get; set; } = "";

    // 60 min (3-vägs 1X2, när bolaget skickar Draw i h2h)
    public double Reg1Odds { get; set; }
    public string Reg1Bookie { get; set; } = "";
    public double RegXOdds { get; set; }
    public string RegXBookie { get; set; } = "";
    public double Reg2Odds { get; set; }
    public string Reg2Bookie { get; set; } = "";

    // Över/Under mål (konsensuslina)
    public double TotalLine { get; set; }
    public double OverOdds { get; set; }
    public string OverBookie { get; set; } = "";
    public double UnderOdds { get; set; }
    public string UnderBookie { get; set; } = "";
}

public class NhlOddsFetchResult
{
    public List<NhlFixtureOdds> Fixtures { get; set; } = [];
    public int? RequestsRemaining { get; set; }
    public int? RequestsUsed { get; set; }
}