using BetterValue.Models;

namespace BetterValue.Service;

public class TennisMarkovService
{
    public TennisPrediction CalculateProbabilities(
        TennisPlayerStats p1,
        TennisPlayerStats p2,
        TennisTourAverages tourAvg,
        string surface,
        int bestOf = 3)
    {
        double mu = tourAvg.GetSurfaceServeAvg(surface);

        double s1 = GetSmoothedServePct(p1, surface, mu);
        double r1 = GetSmoothedReturnPct(p1, surface, 1.0 - mu);
        double s2 = GetSmoothedServePct(p2, surface, mu);
        double r2 = GetSmoothedReturnPct(p2, surface, 1.0 - mu);

        // Sannolikhet att vinna en poäng i egen serve mot just denna motståndare
        double p1ServePt = Math.Clamp(s1 - r2 + (1.0 - mu), 0.35, 0.90);
        double p2ServePt = Math.Clamp(s2 - r1 + (1.0 - mu), 0.35, 0.90);

        double hold1 = CalculateHoldProbability(p1ServePt);
        double hold2 = CalculateHoldProbability(p2ServePt);
        double tb1 = CalculateTiebreakProbability(p1ServePt, p2ServePt);

        var (setDist1, setDist2) = CalculateSetGamesDistribution(hold1, hold2, tb1);

        int setsToWin = bestOf == 5 ? 3 : 2;
        int maxGames = bestOf * 13;

        var dp = new double[setsToWin + 1, setsToWin + 1, maxGames + 1];
        dp[0, 0, 0] = 1.0;

        for (int sA = 0; sA < setsToWin; sA++)
        {
            for (int sB = 0; sB < setsToWin; sB++)
            {
                for (int g = 0; g <= maxGames; g++)
                {
                    double cur = dp[sA, sB, g];
                    if (cur <= 0) continue;

                    for (int sg = 6; sg <= 13; sg++)
                    {
                        if (g + sg > maxGames) continue;
                        dp[sA + 1, sB, g + sg] += cur * setDist1[sg];
                        dp[sA, sB + 1, g + sg] += cur * setDist2[sg];
                    }
                }
            }
        }

        double p1Win = 0, p2Win = 0, p1Straight = 0, p2Straight = 0;
        var totalGamesDist = new double[maxGames + 1];

        for (int sB = 0; sB < setsToWin; sB++)
        {
            for (int g = 0; g <= maxGames; g++)
            {
                double v = dp[setsToWin, sB, g];
                p1Win += v;
                if (sB == 0) p1Straight += v;
                totalGamesDist[g] += v;
            }
        }

        for (int sA = 0; sA < setsToWin; sA++)
        {
            for (int g = 0; g <= maxGames; g++)
            {
                double v = dp[sA, setsToWin, g];
                p2Win += v;
                if (sA == 0) p2Straight += v;
                totalGamesDist[g] += v;
            }
        }

        double expectedGames = 0;
        for (int g = 0; g <= maxGames; g++)
            expectedGames += g * totalGamesDist[g];

        return new TennisPrediction
        {
            Player1ServePointProb = p1ServePt,
            Player2ServePointProb = p2ServePt,
            Player1HoldProb = hold1,
            Player2HoldProb = hold2,
            Player1Win = p1Win,
            Player2Win = p2Win,
            Player1StraightSets = p1Straight,
            Player2StraightSets = p2Straight,
            ExpectedTotalGames = expectedGames,
            TotalGamesDistribution = totalGamesDist
        };
    }

    private static double GetSmoothedServePct(TennisPlayerStats player, string surface, double surfaceTourAvg)
    {
        // 1. Mjuk stabilisering av totalstatistiken mot toursnitt (prior = 150 poäng)
        double overallPct = (player.Overall.ServePointsWon + 150.0 * surfaceTourAvg)
                          / (player.Overall.ServePointsPlayed + 150.0);

        // 2. Blanda in underlagsspecifik statistik baserat på antal spelade poäng (halvvikt vid ~400 poäng)
        if (player.BySurface.TryGetValue(surface, out var surf) && surf.ServePointsPlayed > 0)
        {
            double w = surf.ServePointsPlayed / (surf.ServePointsPlayed + 400.0);
            return w * surf.ServeWinPct + (1.0 - w) * overallPct;
        }

        return overallPct;
    }

    private static double GetSmoothedReturnPct(TennisPlayerStats player, string surface, double surfaceReturnAvg)
    {
        double overallPct = (player.Overall.ReturnPointsWon + 150.0 * surfaceReturnAvg)
                          / (player.Overall.ReturnPointsPlayed + 150.0);

        if (player.BySurface.TryGetValue(surface, out var surf) && surf.ReturnPointsPlayed > 0)
        {
            double w = surf.ReturnPointsPlayed / (surf.ReturnPointsPlayed + 400.0);
            return w * surf.ReturnWinPct + (1.0 - w) * overallPct;
        }

        return overallPct;
    }

    private static double CalculateHoldProbability(double p)
    {
        double q = 1.0 - p;
        double p4 = Math.Pow(p, 4);
        double p3q3 = Math.Pow(p, 3) * Math.Pow(q, 3);
        return p4 * (1.0 + 4.0 * q + 10.0 * q * q) + (20.0 * p3q3 * p * p) / (1.0 - 2.0 * p * q);
    }

    private static double CalculateTiebreakProbability(double pA, double pB)
    {
        var win = new double[7, 7];

        // Vid 6-6 spelas 2 poäng i taget (en serve var)
        double win2 = pA * (1.0 - pB);
        double lose2 = (1.0 - pA) * pB;
        win[6, 6] = win2 / (win2 + lose2);

        for (int a = 6; a >= 0; a--)
        {
            for (int b = 6; b >= 0; b--)
            {
                if (a == 6 && b == 6) continue;

                int pts = a + b;
                bool aServes = pts == 0 || (((pts - 1) / 2) % 2 == 1);
                double pWinPt = aServes ? pA : (1.0 - pB);

                double ifWin = (a + 1 == 7) ? 1.0 : win[a + 1, b];
                double ifLose = (b + 1 == 7) ? 0.0 : win[a, b + 1];

                win[a, b] = pWinPt * ifWin + (1.0 - pWinPt) * ifLose;
            }
        }

        return win[0, 0];
    }

    private static (double[] DistA, double[] DistB) CalculateSetGamesDistribution(double holdA, double holdB, double tbA)
    {
        var distA = new double[14];
        var distB = new double[14];

        // Snitta 50/50 på vem som servar först i setet (okänt före slantsingling)
        foreach (bool aServesFirst in new[] { true, false })
        {
            var state = new double[8, 8];
            state[0, 0] = 1.0;

            for (int totalGames = 0; totalGames <= 11; totalGames++)
            {
                for (int a = 0; a <= Math.Min(6, totalGames); a++)
                {
                    int b = totalGames - a;
                    if (b < 0 || b > 6) continue;
                    if ((a == 6 && b <= 4) || (b == 6 && a <= 4)) continue;

                    double prob = state[a, b];
                    if (prob <= 0) continue;

                    bool aServes = aServesFirst ? (totalGames % 2 == 0) : (totalGames % 2 == 1);
                    double pAWinGame = aServes ? holdA : (1.0 - holdB);

                    state[a + 1, b] += prob * pAWinGame;
                    state[a, b + 1] += prob * (1.0 - pAWinGame);
                }
            }

            for (int b = 0; b <= 4; b++) distA[6 + b] += 0.5 * state[6, b];
            for (int a = 0; a <= 4; a++) distB[6 + a] += 0.5 * state[a, 6];

            distA[12] += 0.5 * state[7, 5];
            distB[12] += 0.5 * state[5, 7];

            distA[13] += 0.5 * state[6, 6] * tbA;
            distB[13] += 0.5 * state[6, 6] * (1.0 - tbA);
        }

        return (distA, distB);
    }
}