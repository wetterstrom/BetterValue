namespace BetterValue.Models;

public class SurfaceServeStats
{
    public int Matches { get; set; }
    public double WeightedServePlayed { get; set; }
    public double WeightedServeWon { get; set; }
    public double WeightedReturnPlayed { get; set; }
    public double WeightedReturnWon { get; set; }

    // Motståndar- och underlagsjusterade deltavärden mot förväntat snitt
    public double WeightedServeDelta { get; set; }
    public double WeightedReturnDelta { get; set; }

    public long OpponentRankSum { get; set; }
    public int RankedOpponentsCount { get; set; }

    public double AvgOpponentRank => RankedOpponentsCount > 0
        ? (double)OpponentRankSum / RankedOpponentsCount
        : 0;

    public double ServeWinPct => WeightedServePlayed > 0 ? WeightedServeWon / WeightedServePlayed : 0;
    public double ReturnWinPct => WeightedReturnPlayed > 0 ? WeightedReturnWon / WeightedReturnPlayed : 0;
    public double ServeDeltaPerPoint => WeightedServePlayed > 0 ? WeightedServeDelta / WeightedServePlayed : 0;
    public double ReturnDeltaPerPoint => WeightedReturnPlayed > 0 ? WeightedReturnDelta / WeightedReturnPlayed : 0;
}

public class TennisPlayerStats
{
    public string Name { get; set; } = "";
    public int LatestRank { get; set; }
    public double OverallElo { get; set; } = 1500.0;
    public int TotalEloMatches { get; set; }

    public Dictionary<string, double> SurfaceElo { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> SurfaceEloMatches { get; } = new(StringComparer.OrdinalIgnoreCase);

    public SurfaceServeStats Overall { get; } = new();
    public Dictionary<string, SurfaceServeStats> BySurface { get; } = new(StringComparer.OrdinalIgnoreCase);

    public double GetSurfaceElo(string surface) =>
        SurfaceElo.TryGetValue(surface, out var elo) ? elo : OverallElo;

    public int GetSurfaceEloMatches(string surface) =>
        SurfaceEloMatches.TryGetValue(surface, out var cnt) ? cnt : 0;

    public int GetSurfaceMatches(string surface) =>
        BySurface.TryGetValue(surface, out var s) ? s.Matches : 0;

    public SurfaceServeStats GetOrCreateSurface(string surface)
    {
        if (!BySurface.TryGetValue(surface, out var stats))
        {
            stats = new SurfaceServeStats();
            BySurface[surface] = stats;
        }
        return stats;
    }
}

public class TennisTourAverages
{
    public double OverallServeWinPct { get; set; } = 0.630;
    public double AverageElo { get; set; } = 1500.0;
    public Dictionary<string, double> ServeWinPctBySurface { get; } = new(StringComparer.OrdinalIgnoreCase);

    public double GetSurfaceServeAvg(string surface) =>
        ServeWinPctBySurface.TryGetValue(surface, out var avg) ? avg : OverallServeWinPct;
}

public class TennisPrediction
{
    public double Player1ServePointProb { get; init; }
    public double Player2ServePointProb { get; init; }
    public double Player1HoldProb { get; init; }
    public double Player2HoldProb { get; init; }

    public double Player1Win { get; init; }
    public double Player2Win { get; init; }
    public double Player1EloWin { get; init; }
    public double Player1PureServeWin { get; init; }

    public double Player1StraightSets { get; init; }
    public double Player2StraightSets { get; init; }
    public double ExpectedTotalGames { get; init; }
    public double MedianGamesLine { get; init; }
    public double[] TotalGamesDistribution { get; init; } = [];
    public List<string> Warnings { get; init; } = [];

    public double OverGamesProb(double line)
    {
        double sum = 0;
        for (int g = 0; g < TotalGamesDistribution.Length; g++)
            if (g > line) sum += TotalGamesDistribution[g];
        return sum;
    }

    public double UnderGamesProb(double line)
    {
        double sum = 0;
        for (int g = 0; g < TotalGamesDistribution.Length; g++)
            if (g < line) sum += TotalGamesDistribution[g];
        return sum;
    }
}