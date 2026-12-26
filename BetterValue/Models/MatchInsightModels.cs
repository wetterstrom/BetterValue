namespace BetterValue.Models;

public sealed record InsightKeyFactor(
    string Category,   // t.ex. "Form", "Trupp", "Modell", "Schema"
    string Text
);

public sealed record MatchInsightResponse(
    string Headline,
    string Pick,
    IReadOnlyList<InsightKeyFactor> KeyFactors,
    string Caveat
);

public sealed record MatchInsightRequest(
    string Sport,
    string HomeTeam,
    string AwayTeam,
    double HomeWinProb,
    double AwayWinProb,
    double? DrawProb,
    string? TotalLineLabel,
    double? ExpectedTotal,
    double? OverProb,
    double? UnderProb,
    string? ExtraContext,
    Dictionary<string, string>? Metrics = null
);


public sealed record MarketOddsInput(
    double? HomeOdds,
    double? DrawOdds,
    double? AwayOdds,
    double? OverOdds,
    double? UnderOdds
);

public sealed record EdgeSummary(
    double? ImpliedProb,
    double? FairProbNoVig,
    double? EdgePercentPoints, // Modell - FairProbNoVig (i procentenheter)
    double? ExpectedValuePct   // (ModelProb * Odds - 1) * 100
);

