using BetterValue.Models;

namespace BetterValue.Service;

public class TennisMarkovService
{
    // 5-punkts normalfördelning för dagsformsvarians mellan seten
    private static readonly (double Z, double Weight)[] FormNodes =
    [
        (-1.65, 0.09),
        (-0.80, 0.24),
        ( 0.00, 0.34),
        ( 0.80, 0.24),
        ( 1.65, 0.09)
    ];

    private const double DailyFormSigma = 0.048;

    public TennisPrediction CalculateProbabilities(
        TennisPlayerStats p1,
        TennisPlayerStats p2,
        TennisTourAverages tourAvg,
        string surface,
        int bestOf = 3)
    {
        double mu = tourAvg.GetSurfaceServeAvg(surface);

        // 1. Underlags- och motståndarjusterade serve/retur-deltan (inget grus-läckage!)
        double sDelta1 = GetBlendedServeDelta(p1, surface);
        double rDelta1 = GetBlendedReturnDelta(p1, surface);
        double sDelta2 = GetBlendedServeDelta(p2, surface);
        double rDelta2 = GetBlendedReturnDelta(p2, surface);

        double rawP1Serve = Math.Clamp(mu + sDelta1 - rDelta2, 0.35, 0.90);
        double rawP2Serve = Math.Clamp(mu + sDelta2 - rDelta1, 0.35, 0.90);

        // 2. Ren Serve/Retur-sannolikhet (med dagsformsvarians)
        double pureServeWin1 = CalculateMatchWinWithVariance(rawP1Serve, rawP2Serve, bestOf);

        // 3. Underlagsblandad Elo-sannolikhet (omräknad för Bo5 vid behov)
        double elo1 = GetBlendedElo(p1, surface);
        double elo2 = GetBlendedElo(p2, surface);
        double eloBo3 = 1.0 / (1.0 + Math.Pow(10.0, (elo2 - elo1) / 400.0));
        double eloWin1 = bestOf == 5 ? ConvertBo3ToBo5(eloBo3) : eloBo3;

        // 4. Blanda 60% Elo + 40% Serve/Retur och kalibrera Markovkedjan symmetriskt
        //    (bevarar spelarnas serve-snitt/game-längd men förankrar matchvinnaren i Elo)
        int minMatches = Math.Min(p1.TotalEloMatches, p2.TotalEloMatches);
        double serveWeight = 0.28 * minMatches / (minMatches + 25.0);
        double targetWin1 = Math.Clamp((1.0 - serveWeight) * eloWin1 + serveWeight * pureServeWin1, 0.02, 0.98);
        double shift = FindCalibrationShift(rawP1Serve, rawP2Serve, bestOf, targetWin1);

        double calP1Serve = Math.Clamp(rawP1Serve + shift, 0.35, 0.90);
        double calP2Serve = Math.Clamp(rawP2Serve - shift, 0.35, 0.90);

        // 5. Kör komplett Markov-simulering integrerad över dagsformsvarians
        int maxGames = bestOf * 13;
        var totalGamesDist = new double[maxGames + 1];
        double p1Win = 0, p2Win = 0, p1Straight = 0, p2Straight = 0;
        double hold1Avg = 0, hold2Avg = 0;

        foreach (var (z, w) in FormNodes)
        {
            double d = z * DailyFormSigma;
            double nodeP1 = Math.Clamp(calP1Serve + d, 0.30, 0.92);
            double nodeP2 = Math.Clamp(calP2Serve - d, 0.30, 0.92);

            var sim = RunSingleMatchMarkov(nodeP1, nodeP2, bestOf);
            p1Win += w * sim.P1Win;
            p2Win += w * sim.P2Win;
            p1Straight += w * sim.P1Straight;
            p2Straight += w * sim.P2Straight;
            hold1Avg += w * sim.Hold1;
            hold2Avg += w * sim.Hold2;

            for (int g = 0; g <= maxGames; g++)
                totalGamesDist[g] += w * sim.GamesDist[g];
        }

        double expectedGames = 0;
        for (int g = 0; g <= maxGames; g++)
            expectedGames += g * totalGamesDist[g];

        double medianLine = FindMedianHalfLine(totalGamesDist, bestOf);
        var warnings = BuildWarnings(p1, p2, surface);

        return new TennisPrediction
        {
            Player1ServePointProb = calP1Serve,
            Player2ServePointProb = calP2Serve,
            Player1HoldProb = hold1Avg,
            Player2HoldProb = hold2Avg,
            Player1Win = p1Win,
            Player2Win = p2Win,
            Player1EloWin = eloWin1,
            Player1PureServeWin = pureServeWin1,
            Player1StraightSets = p1Straight,
            Player2StraightSets = p2Straight,
            ExpectedTotalGames = expectedGames,
            MedianGamesLine = medianLine,
            TotalGamesDistribution = totalGamesDist,
            Warnings = warnings
        };
    }

    private static List<string> BuildWarnings(TennisPlayerStats p1, TennisPlayerStats p2, string surface)
    {
        var list = new List<string>();

        int m1Surf = p1.GetSurfaceMatches(surface);
        int m2Surf = p2.GetSurfaceMatches(surface);

        if (m1Surf < 6) list.Add($"⚠️ {p1.Name} har bara {m1Surf} matcher på {surface} med servestatistik.");
        if (m2Surf < 6) list.Add($"⚠️ {p2.Name} har bara {m2Surf} matcher på {surface} med servestatistik.");

        if (p1.TotalEloMatches < 10) list.Add($"⚠️ {p1.Name} har tunt underlag ({p1.TotalEloMatches} matcher totalt).");
        if (p2.TotalEloMatches < 10) list.Add($"⚠️ {p2.Name} har tunt underlag ({p2.TotalEloMatches} matcher totalt).");

        double opp1 = p1.Overall.AvgOpponentRank;
        double opp2 = p2.Overall.AvgOpponentRank;
        if (opp1 > 0 && opp2 > 0 && Math.Abs(opp1 - opp2) >= 200)
        {
            list.Add($"⚠️ Stor skillnad i motståndarkvalitet (snittrank #{Math.Round(opp1)} mot #{Math.Round(opp2)}).");
        }

        return list;
    }

    private static double GetBlendedElo(TennisPlayerStats player, string surface)
    {
        int surfMatches = player.GetSurfaceEloMatches(surface);
        if (surfMatches <= 0) return player.OverallElo;

        // Närmar sig 50/50 mellan Underlags-Elo och Total-Elo när spelaren har gott om underlagsmatcher
        double wSurf = 0.55 * surfMatches / (surfMatches + 12.0);
        return wSurf * player.GetSurfaceElo(surface) + (1.0 - wSurf) * player.OverallElo;
    }

    private static double GetBlendedServeDelta(TennisPlayerStats player, string surface)
    {
        double overallDelta = player.Overall.WeightedServeDelta / (player.Overall.WeightedServePlayed + 300.0);

        if (player.BySurface.TryGetValue(surface, out var surf) && surf.WeightedServePlayed > 0)
        {
            double surfDelta = surf.WeightedServeDelta / (surf.WeightedServePlayed + 450.0);
            double wSurf = surf.WeightedServePlayed / (surf.WeightedServePlayed + 450.0);
            return Math.Clamp(wSurf * surfDelta + (1.0 - wSurf) * overallDelta, -0.10, 0.10);
        }

        return Math.Clamp(overallDelta, -0.10, 0.10);
    }

    private static double GetBlendedReturnDelta(TennisPlayerStats player, string surface)
    {
        double overallDelta = player.Overall.WeightedReturnDelta / (player.Overall.WeightedReturnPlayed + 300.0);

        if (player.BySurface.TryGetValue(surface, out var surf) && surf.WeightedReturnPlayed > 0)
        {
            double surfDelta = surf.WeightedReturnDelta / (surf.WeightedReturnPlayed + 450.0);
            double wSurf = surf.WeightedReturnPlayed / (surf.WeightedReturnPlayed + 450.0);
            return Math.Clamp(wSurf * surfDelta + (1.0 - wSurf) * overallDelta, -0.10, 0.10);
        }

        return Math.Clamp(overallDelta, -0.10, 0.10);
    }

    private static double FindCalibrationShift(double rawP1, double rawP2, int bestOf, double targetWin1)
    {
        double lo = -0.14, hi = 0.14;
        for (int i = 0; i < 16; i++)
        {
            double mid = 0.5 * (lo + hi);
            double p = CalculateMatchWinWithVariance(
                Math.Clamp(rawP1 + mid, 0.32, 0.91),
                Math.Clamp(rawP2 - mid, 0.32, 0.91),
                bestOf);

            if (p < targetWin1) lo = mid;
            else hi = mid;
        }
        return 0.5 * (lo + hi);
    }

    private static double CalculateMatchWinWithVariance(double baseP1, double baseP2, int bestOf)
    {
        double totalWin = 0;
        foreach (var (z, w) in FormNodes)
        {
            double d = z * DailyFormSigma;
            double p1 = Math.Clamp(baseP1 + d, 0.30, 0.92);
            double p2 = Math.Clamp(baseP2 - d, 0.30, 0.92);

            double hold1 = CalculateHoldProbability(p1);
            double hold2 = CalculateHoldProbability(p2);
            double tb1 = CalculateTiebreakProbability(p1, p2);
            var (setDist1, _) = CalculateSetGamesDistribution(hold1, hold2, tb1);

            double s = 0;
            for (int sg = 6; sg <= 13; sg++) s += setDist1[sg];

            double mWin = bestOf == 5
                ? s * s * s * (10.0 - 15.0 * s + 6.0 * s * s)
                : s * s * (3.0 - 2.0 * s);

            totalWin += w * mWin;
        }
        return totalWin;
    }

    private static double ConvertBo3ToBo5(double p3)
    {
        double lo = 0.01, hi = 0.99;
        for (int i = 0; i < 16; i++)
        {
            double s = 0.5 * (lo + hi);
            double val = s * s * (3.0 - 2.0 * s);
            if (val < p3) lo = s;
            else hi = s;
        }
        double setP = 0.5 * (lo + hi);
        return setP * setP * setP * (10.0 - 15.0 * setP + 6.0 * setP * setP);
    }

    private static double FindMedianHalfLine(double[] gamesDist, int bestOf)
    {
        int minG = bestOf == 5 ? 24 : 15;
        int maxG = bestOf == 5 ? 46 : 28;
        double bestLine = bestOf == 5 ? 37.5 : 21.5;
        double bestDiff = double.MaxValue;

        for (int g = minG; g <= maxG; g++)
        {
            double line = g + 0.5;
            double over = 0;
            for (int k = g + 1; k < gamesDist.Length; k++) over += gamesDist[k];

            double diff = Math.Abs(over - 0.5);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                bestLine = line;
            }
        }
        return bestLine;
    }

    private static (double P1Win, double P2Win, double P1Straight, double P2Straight, double Hold1, double Hold2, double[] GamesDist)
        RunSingleMatchMarkov(double p1ServePt, double p2ServePt, int bestOf)
    {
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

        return (p1Win, p2Win, p1Straight, p2Straight, hold1, hold2, totalGamesDist);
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