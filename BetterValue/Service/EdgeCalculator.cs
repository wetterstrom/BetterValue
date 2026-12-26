using BetterValue.Models;

namespace BetterValue.Service;

public static class EdgeCalculator
{
    public static EdgeSummary Calculate(double modelProb, double? odds, params double?[] marketGroupOdds)
    {
        if (odds is null or <= 1.0)
            return new EdgeSummary(null, null, null, null);

        double implied = 1.0 / odds.Value;

        double? fairProb = null;
        var validGroup = marketGroupOdds.Where(o => o is > 1.0).Select(o => 1.0 / o!.Value).ToArray();
        if (validGroup.Length >= 2)
        {
            double sumImplied = validGroup.Sum();
            if (sumImplied > 0)
                fairProb = implied / sumImplied;
        }

        double referenceProb = fairProb ?? implied;
        double edgePp = (modelProb - referenceProb) * 100.0;
        double evPct = (modelProb * odds.Value - 1.0) * 100.0;

        return new EdgeSummary(
            ImpliedProb: implied,
            FairProbNoVig: fairProb,
            EdgePercentPoints: edgePp,
            ExpectedValuePct: evPct
        );
    }
}