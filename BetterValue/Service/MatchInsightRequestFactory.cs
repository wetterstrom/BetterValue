using BetterValue.Models;

namespace BetterValue.Service;

public static class MatchInsightRequestFactory
{
    public static MatchInsightRequest ForHockey(
        string leagueLabel,
        string homeTeam,
        string awayTeam,
        HockeyMatchProbabilities calc,
        bool homeBackToBack,
        bool awayBackToBack,
        string homeGoalieAdjustment,
        string awayGoalieAdjustment,
        string? extraContext) => new(
        Sport: $"Hockey ({leagueLabel})",
        HomeTeam: homeTeam,
        AwayTeam: awayTeam,
        HomeWinProb: calc.HomeMoneyline,
        AwayWinProb: calc.AwayMoneyline,
        DrawProb: calc.DrawReg,
        TotalLineLabel: "5.5 mål",
        OverProb: calc.Over55,
        UnderProb: calc.Under55,
        ExpectedTotal: calc.ExpectedHomeGoals + calc.ExpectedAwayGoals,
        Metrics: new()
        {
            ["xG Hemma"] = calc.ExpectedHomeGoals.ToString("F2"),
            ["xG Borta"] = calc.ExpectedAwayGoals.ToString("F2"),
            ["Puckline -1.5 (Hemma)"] = $"{calc.HomePucklineMinus15 * 100:F1}%",
            ["Puckline -1.5 (Borta)"] = $"{calc.AwayPucklineMinus15 * 100:F1}%",
            ["Back-to-back (Hemma)"] = homeBackToBack ? "Ja" : "Nej",
            ["Back-to-back (Borta)"] = awayBackToBack ? "Ja" : "Nej",
            ["Målvaktsjustering (Hemma)"] = homeGoalieAdjustment,
            ["Målvaktsjustering (Borta)"] = awayGoalieAdjustment
        },
        ExtraContext: Clean(extraContext)
    );

    public static MatchInsightRequest ForFootball(
        string league,
        string homeTeam,
        string awayTeam,
        MatchProbabilities calc,
        string? extraContext)
    {
        double pHomeZero = Math.Exp(-calc.ExpectedHomeGoals);
        double pAwayZero = Math.Exp(-calc.ExpectedAwayGoals);
        double bttsYes = (1.0 - pHomeZero) * (1.0 - pAwayZero);

        return new(
            Sport: string.IsNullOrWhiteSpace(league) ? "Fotboll" : $"Fotboll ({league})",
            HomeTeam: homeTeam,
            AwayTeam: awayTeam,
            HomeWinProb: calc.HomeWin,
            AwayWinProb: calc.AwayWin,
            DrawProb: calc.Draw,
            TotalLineLabel: "2.5 mål",
            OverProb: calc.Over25,
            UnderProb: calc.Under25,
            ExpectedTotal: calc.ExpectedHomeGoals + calc.ExpectedAwayGoals,
            Metrics: new()
            {
                ["xG Hemma"] = calc.ExpectedHomeGoals.ToString("F2"),
                ["xG Borta"] = calc.ExpectedAwayGoals.ToString("F2"),
                ["Över 3.5 mål"] = $"{calc.Over35 * 100:F1}%",
                ["Under 3.5 mål"] = $"{calc.Under35 * 100:F1}%",
                ["BLGM Ja"] = $"{bttsYes * 100:F1}%"
            },
            ExtraContext: Clean(extraContext)
        );
    }

    public static MatchInsightRequest ForTennis(
        string surface,
        int bestOf,
        TennisPlayerStats p1,
        TennisPlayerStats p2,
        TennisPrediction pred,
        string? extraContext)
    {
        var metrics = new Dictionary<string, string>
        {
            ["Underlag"] = surface,
            ["Format"] = $"Bäst av {bestOf}",
            [$"{p1.Name} Hold%"] = $"{pred.Player1HoldProb * 100:F1}%",
            [$"{p2.Name} Hold%"] = $"{pred.Player2HoldProb * 100:F1}%",
            [$"{p1.Name} Elo ({surface})"] = $"{Math.Round(p1.OverallElo)} ({Math.Round(p1.GetSurfaceElo(surface))})",
            [$"{p2.Name} Elo ({surface})"] = $"{Math.Round(p2.OverallElo)} ({Math.Round(p2.GetSurfaceElo(surface))})",
            [$"{p1.Name} Raka set"] = $"{pred.Player1StraightSets * 100:F1}%",
            [$"{p2.Name} Raka set"] = $"{pred.Player2StraightSets * 100:F1}%",
            ["Elo-modell vinstchans"] = $"{pred.Player1EloWin * 100:F0}% / {100 - pred.Player1EloWin * 100:F0}%",
            ["Serve/Retur vinstchans"] = $"{pred.Player1PureServeWin * 100:F0}% / {100 - pred.Player1PureServeWin * 100:F0}%"
        };

        if (pred.Warnings.Any())
            metrics["Modellvarningar"] = string.Join("; ", pred.Warnings);

        return new(
            Sport: $"Tennis ({surface}, Bo{bestOf})",
            HomeTeam: p1.Name,
            AwayTeam: p2.Name,
            HomeWinProb: pred.Player1Win,
            AwayWinProb: pred.Player2Win,
            DrawProb: null,
            TotalLineLabel: $"{pred.MedianGamesLine:F1} game",
            OverProb: pred.OverGamesProb(pred.MedianGamesLine),
            UnderProb: pred.UnderGamesProb(pred.MedianGamesLine),
            ExpectedTotal: pred.ExpectedTotalGames,
            Metrics: metrics,
            ExtraContext: Clean(extraContext)
        );
    }

    private static string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}