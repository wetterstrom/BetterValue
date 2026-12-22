namespace BetterValue.Models;

public sealed record MatchInsightRequest(
    string Sport,                  // t.ex. "NHL"
    string HomeTeam,               // t.ex. "CBJ"
    string AwayTeam,               // t.ex. "MTL"
    double ExpectedHomeGoals,      // t.ex. 2.98
    double ExpectedAwayGoals,      // t.ex. 3.03
    double HomeMoneylineProb,      // 0..1
    double AwayMoneylineProb,      // 0..1
    double Over55Prob,             // 0..1
    double Under55Prob,            // 0..1
    double HomePucklineMinus15Prob,
    double AwayPucklineMinus15Prob,
    bool HomeBackToBack,
    bool AwayBackToBack,
    string HomeGoalieAdjustment,   // t.ex. "Normal (0%)"
    string AwayGoalieAdjustment,   // t.ex. "Normal (0%)"
    string? ExtraContext           // Valfri fritext: skador, troliga målvakter, form
);

public sealed record MatchInsightResponse(
    string Headline,               // Kort slutsats, 1 mening
    string Pick,                   // Konkret speltips, t.ex. "Under 5.5 mål" eller "Avstå"
    string[] KeyFactors,           // 2–3 korta punkter
    string Caveat                  // Brasklapp / variansrisk
);