using BetterValue.Models;

namespace BetterValue.Service;

public class AppStateService
{
    public HockeyPageState Hockey { get; } = new();
    public FootballPageState Football { get; } = new();
}

public class HockeyPageState
{
    public string LoadedFileName { get; set; } = "";
    public List<HockeyDataMatch> Teams { get; set; } = new();
    public HockeyLeagueAverages? LeagueAverages { get; set; }

    public string SelectedHomeTeam { get; set; } = "";
    public string SelectedAwayTeam { get; set; } = "";
    public double HomeGoalieFactor { get; set; } = 1.0;
    public double AwayGoalieFactor { get; set; } = 1.0;
    public bool HomeBackToBack { get; set; }
    public bool AwayBackToBack { get; set; }
    public HockeyMatchProbabilities? CalcResult { get; set; }

    public string SelectedLeague { get; set; } = "icehockey_nhl";
    public string SelectedBookmaker { get; set; } = "unibet_se";
    public string? OddsError { get; set; }
    public int? OddsRemaining { get; set; }
    public int FetchedFixturesCount { get; set; }
    public bool HasRunScanner { get; set; }
    public List<string> UnmatchedTeams { get; set; } = new();

    public List<HockeyScannerRow> ScannerRows { get; set; } = new();
    public List<HockeyScannerResult> ScannedResults { get; set; } = new();

    public void Clear()
    {
        LoadedFileName = "";
        Teams.Clear();
        LeagueAverages = null;
        SelectedHomeTeam = "";
        SelectedAwayTeam = "";
        HomeGoalieFactor = 1.0;
        AwayGoalieFactor = 1.0;
        HomeBackToBack = false;
        AwayBackToBack = false;
        CalcResult = null;
        OddsError = null;
        FetchedFixturesCount = 0;
        HasRunScanner = false;
        UnmatchedTeams.Clear();
        ScannerRows.Clear();
        ScannedResults.Clear();
    }
}

public class FootballPageState
{
    public List<string> LoadedFileNames { get; set; } = new();
    public string ActiveTab { get; set; } = "overview";

    public Dictionary<string, List<Team>> TeamsByLeague { get; set; } = new();
    public List<FootballDataMatch> AllMatches { get; set; } = new();
    public List<string> AvailableLeagues { get; set; } = new();
    public string SelectedLeague { get; set; } = "";

    public List<FootballDataMatch> Matches { get; set; } = new();
    public List<Team> Teams { get; set; } = new();
    public string? ErrorMessage { get; set; }

    public string SelectedHomeTeam { get; set; } = "";
    public string SelectedAwayTeam { get; set; } = "";
    public MatchProbabilities? CalcResult { get; set; }

    public double Odds1 { get; set; } = 2.00;
    public double OddsX { get; set; } = 3.20;
    public double Odds2 { get; set; } = 3.50;

    public double OddsO25 { get; set; } = 1.85;
    public double OddsU25 { get; set; } = 1.85;
    public double OddsO35 { get; set; } = 3.20;
    public double OddsU35 { get; set; } = 1.30;

    public double OddsBttsYes { get; set; }
    public double OddsBttsNo { get; set; }

    public double CornerHomeExp { get; set; } = 5.2;
    public double CornerAwayExp { get; set; } = 4.6;
    public double CornerLine { get; set; } = 9.5;
    public double OddsCornersOver { get; set; }
    public double OddsCornersUnder { get; set; }

    public List<FootballScannerRow> ScannerRows { get; set; } = new();
    public List<FootballScannerResult> ScannedResults { get; set; } = new();
    public HashSet<DateTime?> ExpandedDays { get; set; } = new();
    public bool HasRunScanner { get; set; }

    public void Clear()
    {
        LoadedFileNames.Clear();
        ActiveTab = "overview";
        TeamsByLeague.Clear();
        AllMatches.Clear();
        AvailableLeagues.Clear();
        SelectedLeague = "";
        Matches.Clear();
        Teams.Clear();
        ErrorMessage = null;
        SelectedHomeTeam = "";
        SelectedAwayTeam = "";
        CalcResult = null;
        Odds1 = 2.00;
        OddsX = 3.20;
        Odds2 = 3.50;
        OddsO25 = 1.85;
        OddsU25 = 1.85;
        OddsO35 = 3.20;
        OddsU35 = 1.30;
        OddsBttsYes = 0;
        OddsBttsNo = 0;
        CornerHomeExp = 5.2;
        CornerAwayExp = 4.6;
        CornerLine = 9.5;
        OddsCornersOver = 0;
        OddsCornersUnder = 0;
        ScannerRows.Clear();
        ScannedResults.Clear();
        ExpandedDays.Clear();
        HasRunScanner = false;
    }
}

public class HockeyScannerRow
{
    public string StartTime { get; set; } = "";
    public string HomeTeam { get; set; } = "";
    public string AwayTeam { get; set; } = "";
    public double Odds1 { get; set; } = 0;
    public string HomeBookie { get; set; } = "";
    public double Odds2 { get; set; } = 0;
    public string AwayBookie { get; set; } = "";
    public double Reg1Odds { get; set; } = 0;
    public string Reg1Bookie { get; set; } = "";
    public double RegXOdds { get; set; } = 0;
    public string RegXBookie { get; set; } = "";
    public double Reg2Odds { get; set; } = 0;
    public string Reg2Bookie { get; set; } = "";
    public string GoalLine { get; set; } = "5.5";
    public double OddsOver { get; set; } = 0;
    public string OverBookie { get; set; } = "";
    public double OddsUnder { get; set; } = 0;
    public string UnderBookie { get; set; } = "";
}

public record HockeyScannerResult(
    string StartTime,
    string Match,
    string ExpectedGoals,
    string Pick,
    double EV,
    double Prob,
    double Odds,
    string Bookie
);

public class FootballScannerRow
{
    public string League { get; set; } = "";
    public string HomeTeam { get; set; } = "";
    public string AwayTeam { get; set; } = "";
    public double Odds1 { get; set; } = 2.00;
    public double OddsX { get; set; } = 3.20;
    public double Odds2 { get; set; } = 3.50;
    public double OddsOver25 { get; set; } = 0;
    public double OddsUnder25 { get; set; } = 0;

    // BLGM (Båda lagen gör mål / BTTS)
    public double OddsBttsYes { get; set; } = 0;
    public double OddsBttsNo { get; set; } = 0;

    // Hörnor (Över/Under)
    public double CornerLine { get; set; } = 9.5;
    public double ExpectedHomeCorners { get; set; } = 0; // Valfritt om du har egen modell
    public double ExpectedAwayCorners { get; set; } = 0; // Valfritt om du har egen modell
    public double OddsCornersOver { get; set; } = 0;
    public double OddsCornersUnder { get; set; } = 0;

    public DateTime? MatchDate { get; set; }
}
public record FootballScannerResult(
    string HomeTeam,
    string AwayTeam,
    string BestPick,
    double BestEV,
    double BestProb,
    double BestOdds,
    DateTime? MatchDate = null
);