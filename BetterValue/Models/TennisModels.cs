namespace BetterValue.Models;

public class SurfaceServeStats
{
    public int Matches { get; set; }
    public int ServePointsPlayed { get; set; }
    public int ServePointsWon { get; set; }
    public int ReturnPointsPlayed { get; set; }
    public int ReturnPointsWon { get; set; }

    public double ServeWinPct => ServePointsPlayed > 0 ? (double)ServePointsWon / ServePointsPlayed : 0;
    public double ReturnWinPct => ReturnPointsPlayed > 0 ? (double)ReturnPointsWon / ReturnPointsPlayed : 0;
}

public class TennisPlayerStats
{
    public string Name { get; set; } = "";
    public SurfaceServeStats Overall { get; } = new();
    public Dictionary<string, SurfaceServeStats> BySurface { get; } = new(StringComparer.OrdinalIgnoreCase);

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
    public double OverallServeWinPct { get; set; } = 0.635;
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
    public double Player1StraightSets { get; init; }
    public double Player2StraightSets { get; init; }
    public double ExpectedTotalGames { get; init; }
    public double[] TotalGamesDistribution { get; init; } = [];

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

