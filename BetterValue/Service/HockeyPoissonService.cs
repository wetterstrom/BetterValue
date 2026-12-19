using BetterValue.Models;
using System;

namespace BetterValue.Service;

public record HockeyLeagueAverages(
    double AllAvg,
    double EsAvg,
    double PpAvg,
    double OtherAvg
);

public class HockeyMatchProbabilities
{
    public double ExpectedHomeGoals { get; set; }
    public double ExpectedAwayGoals { get; set; }

    public double HomeWinReg { get; set; } // 1 (60 min)
    public double DrawReg { get; set; }    // X (60 min)
    public double AwayWinReg { get; set; } // 2 (60 min)

    public double HomeMoneyline { get; set; } // Inkl. OT/Straffar
    public double AwayMoneyline { get; set; } // Inkl. OT/Straffar

    public double HomePucklineMinus15 { get; set; } // Hemma -1.5 (vinst med 2+ mål)
    public double AwayPucklineMinus15 { get; set; } // Borta -1.5 (vinst med 2+ mål)

    public double Over55 { get; set; }
    public double Under55 { get; set; }
    public double Over65 { get; set; }
    public double Under65 { get; set; }
    public double Over45 { get; set; }
    public double Under45 { get; set; }
    public double Push50 { get; set; } // Sannolikhet för exakt 5 mål (insatsen tillbaka på 5.0-linan)
}

public class HockeyPoissonService
{
    // Krympning mot ligasnittet (fiktiva "snittmatcher" som bromsar brus)
    private const double EsPriorGames = 15.0;
    private const double PpPriorGames = 40.0;

    // Justerar upp kryss-sannolikheten från ren Poisson (~16%) mot NHL-snitt (~22–23%)
    private const double DrawBoost = 1.50;

    public HockeyLeagueAverages CalculateLeagueAverages(IEnumerable<HockeyDataMatch> teams)
    {
        var list = teams.Where(t => t.games_played > 0).ToList();
        if (!list.Any())
            return new HockeyLeagueAverages(3.05, 2.10, 0.58, 0.37);

        double allAvg = list.Average(t => (t.AllAttackPerGame + t.AllDefensePerGame) / 2.0);
        if (allAvg <= 0) allAvg = 3.05;

        var withBreakdown = list.Where(t => t.HasSituationBreakdown && t.EsAttackPerGame > 0).ToList();
        if (!withBreakdown.Any())
            return new HockeyLeagueAverages(allAvg, 0, 0, 0);

        double esAvg = withBreakdown.Average(t => (t.EsAttackPerGame + t.EsDefensePerGame) / 2.0);
        double ppAvg = withBreakdown.Average(t => (t.PpAttackPerGame + t.PkDefensePerGame) / 2.0);

        // Resterande mål (4v4, SHG, 6v5/EN) så totalsnittet exakt matchar ligan
        double otherAvg = Math.Max(0.0, allAvg - esAvg - ppAvg);

        return new HockeyLeagueAverages(allAvg, esAvg, ppAvg, otherAvg);
    }

    public HockeyMatchProbabilities CalculateProbabilities(
    HockeyDataMatch home,
    HockeyDataMatch away,
    HockeyLeagueAverages? league = null,
    double homeGoalieFactor = 1.0,
    double awayGoalieFactor = 1.0,
    bool homeBackToBack = false,
    bool awayBackToBack = false)
    {
        league ??= new HockeyLeagueAverages(3.05, 2.10, 0.58, 0.37);

        double homeExpGoals;
        double awayExpGoals;

        // Multiplikativ 5v5 + Special Teams med krympning mot ligasnittet
        bool useBreakdown = home.HasSituationBreakdown && away.HasSituationBreakdown
                            && league.EsAvg > 0 && league.PpAvg > 0
                            && home.EsAttackPerGame > 0 && away.EsAttackPerGame > 0;

        if (useBreakdown)
        {
            double hEsAtk = Shrink(home.EsAttackPerGame, league.EsAvg, home.games_played, EsPriorGames);
            double aEsDef = Shrink(away.EsDefensePerGame, league.EsAvg, away.games_played, EsPriorGames);
            double aEsAtk = Shrink(away.EsAttackPerGame, league.EsAvg, away.games_played, EsPriorGames);
            double hEsDef = Shrink(home.EsDefensePerGame, league.EsAvg, home.games_played, EsPriorGames);

            double hPpAtk = Shrink(home.PpAttackPerGame, league.PpAvg, home.games_played, PpPriorGames);
            double aPkDef = Shrink(away.PkDefensePerGame, league.PpAvg, away.games_played, PpPriorGames);
            double aPpAtk = Shrink(away.PpAttackPerGame, league.PpAvg, away.games_played, PpPriorGames);
            double hPkDef = Shrink(home.PkDefensePerGame, league.PpAvg, home.games_played, PpPriorGames);

            double homeEs = (hEsAtk * aEsDef) / league.EsAvg;
            double awayEs = (aEsAtk * hEsDef) / league.EsAvg;

            double homePp = (hPpAtk * aPkDef) / league.PpAvg;
            double awayPp = (aPpAtk * hPkDef) / league.PpAvg;

            homeExpGoals = homeEs + homePp + league.OtherAvg;
            awayExpGoals = awayEs + awayPp + league.OtherAvg;
        }
        else
        {
            // Fallback till multiplikativ "all"-modell med krympning
            double rawHAtk = home.AllAttackPerGame > 0 ? home.AllAttackPerGame : home.xGoalsFor / Math.Max(1, home.games_played);
            double rawADef = away.AllDefensePerGame > 0 ? away.AllDefensePerGame : away.xGoalsAgainst / Math.Max(1, away.games_played);
            double rawAAtk = away.AllAttackPerGame > 0 ? away.AllAttackPerGame : away.xGoalsFor / Math.Max(1, away.games_played);
            double rawHDef = home.AllDefensePerGame > 0 ? home.AllDefensePerGame : home.xGoalsAgainst / Math.Max(1, home.games_played);

            double hAtk = Shrink(rawHAtk, league.AllAvg, home.games_played, EsPriorGames);
            double aDef = Shrink(rawADef, league.AllAvg, away.games_played, EsPriorGames);
            double aAtk = Shrink(rawAAtk, league.AllAvg, away.games_played, EsPriorGames);
            double hDef = Shrink(rawHDef, league.AllAvg, home.games_played, EsPriorGames);

            homeExpGoals = (hAtk * aDef) / league.AllAvg;
            awayExpGoals = (aAtk * hDef) / league.AllAvg;
        }

        // Hemmafördel (~4%)
        homeExpGoals *= 1.04;
        awayExpGoals *= 0.96;

        // Målvaktsfaktor påverkar MOTSTÅNDARENS förväntade mål
        homeExpGoals *= awayGoalieFactor;
        awayExpGoals *= homeGoalieFactor;

        // Back-to-Back (spelade igår: -5% eget anfall, +5% insläppta)
        if (homeBackToBack)
        {
            homeExpGoals *= 0.95;
            awayExpGoals *= 1.05;
        }
        if (awayBackToBack)
        {
            awayExpGoals *= 0.95;
            homeExpGoals *= 1.05;
        }

        homeExpGoals = Math.Max(0.4, homeExpGoals);
        awayExpGoals = Math.Max(0.4, awayExpGoals);

        var probs = new HockeyMatchProbabilities
        {
            ExpectedHomeGoals = homeExpGoals,
            ExpectedAwayGoals = awayExpGoals
        };

        double baseTotal = 0;
        double regTotal = 0;

        // Simulera upp till 15 mål per lag
        for (int h = 0; h <= 15; h++)
        {
            for (int a = 0; a <= 15; a++)
            {
                double rawProb = Poisson(h, homeExpGoals) * Poisson(a, awayExpGoals);
                baseTotal += rawProb;

                // Kryssboost används för 1X2 / Puckline / Moneyline
                double regProb = (h == a) ? rawProb * DrawBoost : rawProb;
                regTotal += regProb;

                if (h > a)
                {
                    probs.HomeWinReg += regProb;
                    if (h - a >= 2) probs.HomePucklineMinus15 += regProb;
                }
                else if (a > h)
                {
                    probs.AwayWinReg += regProb;
                    if (a - h >= 2) probs.AwayPucklineMinus15 += regProb;
                }
                else
                {
                    probs.DrawReg += regProb;
                }

                // Över/Under hålls på okorrigerad fördelning (rawProb) så att boostade kryss inte blåser upp totaler
                int totalGoalsInclOt = (h == a) ? (h + a + 1) : (h + a);

                if (totalGoalsInclOt > 4.5) probs.Over45 += rawProb;
                else probs.Under45 += rawProb;

                if (totalGoalsInclOt == 5) probs.Push50 += rawProb;

                if (totalGoalsInclOt > 5.5) probs.Over55 += rawProb;
                else probs.Under55 += rawProb;

                if (totalGoalsInclOt > 6.5) probs.Over65 += rawProb;
                else probs.Under65 += rawProb;
            }
        }

        if (regTotal > 0)
        {
            probs.HomeWinReg /= regTotal;
            probs.DrawReg /= regTotal;
            probs.AwayWinReg /= regTotal;
            probs.HomePucklineMinus15 /= regTotal;
            probs.AwayPucklineMinus15 /= regTotal;
        }

        if (baseTotal > 0)
        {
            probs.Over45 /= baseTotal;
            probs.Under45 /= baseTotal;
            probs.Push50 /= baseTotal;
            probs.Over55 /= baseTotal;
            probs.Under55 /= baseTotal;
            probs.Over65 /= baseTotal;
            probs.Under65 /= baseTotal;
        }

        // Lätt styrkeviktad OT/SO-fördelning istället för stel 50/50
        double homeStrengthShare = homeExpGoals / (homeExpGoals + awayExpGoals);
        double homeOtWinRate = Math.Clamp(0.50 + (homeStrengthShare - 0.50) * 0.35, 0.42, 0.58);

        probs.HomeMoneyline = probs.HomeWinReg + (probs.DrawReg * homeOtWinRate);
        probs.AwayMoneyline = probs.AwayWinReg + (probs.DrawReg * (1.0 - homeOtWinRate));

        return probs;

    }

    private static double Shrink(double teamRate, double leagueAvg, int gamesPlayed, double priorGames)
    {
        if (gamesPlayed <= 0) return leagueAvg;
        return (teamRate * gamesPlayed + leagueAvg * priorGames) / (gamesPlayed + priorGames);
    }

    private static double Poisson(int k, double lambda)
    {
        return (Math.Pow(lambda, k) * Math.Exp(-lambda)) / Factorial(k);
    }

    private static double Factorial(int n)
    {
        if (n <= 1) return 1.0;
        double result = 1.0;
        for (int i = 2; i <= n; i++) result *= i;
        return result;
    }
}