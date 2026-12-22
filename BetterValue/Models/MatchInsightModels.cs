namespace BetterValue.Models;

public sealed record MatchInsightRequest(
    string Sport,                          // t.ex. "Hockey (NHL)", "Fotboll (E0)", "Tennis (Hard, Bo3)"
    string HomeTeam,                       // Hemmalag eller Spelare 1
    string AwayTeam,                       // Bortalag eller Spelare 2
    double HomeWinProb,                    // 0..1 (ML / 1 / Spelare 1)
    double AwayWinProb,                    // 0..1 (ML / 2 / Spelare 2)
    double? DrawProb,                      // 0..1 (endast fotboll / 60 min)
    string TotalLineLabel,                 // t.ex. "5.5 mål", "2.5 mål", "22.5 game"
    double OverProb,                       // 0..1
    double UnderProb,                      // 0..1
    double? ExpectedTotal,                 // t.ex. xG totalt eller snitt antal game
    Dictionary<string, string> Metrics,    // Sportspecifika nyckeltal
    string? ExtraContext                   // Din valfria fritext (skador, form osv.)
);

public sealed record MatchInsightResponse(
    string Headline,
    string Pick,
    string[] KeyFactors,
    string Caveat
);