using Microsoft.AspNetCore.Components.Forms;
using System.Globalization;

namespace BetterValue.Service;

public record UpcomingFixture(
    string League,
    string Date,
    string HomeTeam,
    string AwayTeam,
    double Odds1,
    double OddsX,
    double Odds2,
    double OddsOver25,
    double OddsUnder25
);

public class FixtureCsvParserService
{
    public async Task<(bool IsFixturesFile, List<UpcomingFixture> Fixtures)> TryParseFixturesAsync(IBrowserFile file)
    {
        var fixtures = new List<UpcomingFixture>();

        using var stream = file.OpenReadStream(maxAllowedSize: 10 * 1024 * 1024);
        using var reader = new StreamReader(stream);

        var headerLine = await reader.ReadLineAsync();
        if (string.IsNullOrWhiteSpace(headerLine))
            return (false, fixtures);

        headerLine = headerLine.TrimStart('\uFEFF');
        var headers = headerLine
            .Split(',')
            .Select(h => h.Trim().Trim('"'))
            .ToList();

        int FindCol(params string[] names)
        {
            foreach (var name in names)
            {
                int idx = headers.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) return idx;
            }
            return -1;
        }

        // Har filen målkolumner är det historisk data, inte fixtures.csv
        if (FindCol("FTHG", "HG") >= 0 && FindCol("FTAG", "AG") >= 0)
            return (false, fixtures);

        int divCol = FindCol("Div");
        int dateCol = FindCol("Date");
        int homeCol = FindCol("HomeTeam", "Home");
        int awayCol = FindCol("AwayTeam", "Away");

        int odds1Col = FindCol("B365H", "PSH", "AvgH", "MaxH");
        int oddsXCol = FindCol("B365D", "PSD", "AvgD", "MaxD");
        int odds2Col = FindCol("B365A", "PSA", "AvgA", "MaxA");

        int oddsO25Col = FindCol("B365>2.5", "P>2.5", "Avg>2.5", "Max>2.5");
        int oddsU25Col = FindCol("B365<2.5", "P<2.5", "Avg<2.5", "Max<2.5");

        if (homeCol < 0 || awayCol < 0)
            return (false, fixtures);

        string? line;
        while ((line = await reader.ReadLineAsync()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            var cols = line.Split(',');
            string div = GetString(cols, divCol);
            string home = GetString(cols, homeCol);
            string away = GetString(cols, awayCol);

            if (string.IsNullOrEmpty(home) || string.IsNullOrEmpty(away))
                continue;

            double o1 = GetDouble(cols, odds1Col);
            double oX = GetDouble(cols, oddsXCol);
            double o2 = GetDouble(cols, odds2Col);
            double oOver25 = GetDouble(cols, oddsO25Col);
            double oUnder25 = GetDouble(cols, oddsU25Col);

            bool has1X2 = o1 > 1.0 && oX > 1.0 && o2 > 1.0;
            bool hasOU = oOver25 > 1.0 && oUnder25 > 1.0;
            if (!has1X2 && !hasOU)
                continue;

            fixtures.Add(new UpcomingFixture(
                League: div,
                Date: GetString(cols, dateCol),
                HomeTeam: home,
                AwayTeam: away,
                Odds1: o1,
                OddsX: oX,
                Odds2: o2,
                OddsOver25: oOver25,
                OddsUnder25: oUnder25
            ));
        }

        return (true, fixtures);
    }

    private static string GetString(string[] cols, int idx)
    {
        if (idx < 0 || idx >= cols.Length) return "";
        return cols[idx].Trim().Trim('"');
    }

    private static double GetDouble(string[] cols, int idx)
    {
        var raw = GetString(cols, idx).Replace(",", ".");
        return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double val) ? val : 0;
    }
}