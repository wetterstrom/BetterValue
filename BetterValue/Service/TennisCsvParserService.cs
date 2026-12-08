using BetterValue.Models;
using Microsoft.AspNetCore.Components.Forms;
using System.Globalization;

namespace BetterValue.Service;

public class TennisCsvParserService
{
    public async Task<(List<TennisPlayerStats> Players, TennisTourAverages TourAverages, int MatchCount)> ParseFilesAsync(
        IReadOnlyList<IBrowserFile> files)
    {
        var playerMap = new Dictionary<string, TennisPlayerStats>(StringComparer.OrdinalIgnoreCase);
        var surfSvPts = new Dictionary<string, (long Won, long Played)>(StringComparer.OrdinalIgnoreCase);
        long totalSvWon = 0, totalSvPlayed = 0;
        int matchCount = 0;

        foreach (var file in files)
        {
            using var stream = file.OpenReadStream(maxAllowedSize: 30 * 1024 * 1024);
            using var reader = new StreamReader(stream);

            var headerLine = await reader.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(headerLine)) continue;

            headerLine = headerLine.TrimStart('\uFEFF');
            var headers = SplitCsvLine(headerLine);

            int Col(string name) => headers.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));

            int surfaceCol = Col("surface");
            int wNameCol = Col("winner_name");
            int lNameCol = Col("loser_name");
            int wSvptCol = Col("w_svpt");
            int w1stWonCol = Col("w_1stWon");
            int w2ndWonCol = Col("w_2ndWon");
            int lSvptCol = Col("l_svpt");
            int l1stWonCol = Col("l_1stWon");
            int l2ndWonCol = Col("l_2ndWon");

            if (wNameCol < 0 || lNameCol < 0 || wSvptCol < 0 || lSvptCol < 0)
                throw new InvalidOperationException("Filen saknar TennisMyLife-kolumner (winner_name, loser_name, w_svpt, l_svpt).");

            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var cols = SplitCsvLine(line);

                string winner = GetStr(cols, wNameCol);
                string loser = GetStr(cols, lNameCol);
                string surface = NormalizeSurface(GetStr(cols, surfaceCol));

                int wSvpt = GetInt(cols, wSvptCol);
                int wSvWon = GetInt(cols, w1stWonCol) + GetInt(cols, w2ndWonCol);
                int lSvpt = GetInt(cols, lSvptCol);
                int lSvWon = GetInt(cols, l1stWonCol) + GetInt(cols, l2ndWonCol);

                // Hoppa över matcher utan servestatistik (t.ex. walkovers)
                if (string.IsNullOrEmpty(winner) || string.IsNullOrEmpty(loser) || wSvpt <= 0 || lSvpt <= 0)
                    continue;

                matchCount++;

                // Uppdatera toursnitt
                totalSvWon += wSvWon + lSvWon;
                totalSvPlayed += wSvpt + lSvpt;

                surfSvPts.TryGetValue(surface, out var sAgg);
                surfSvPts[surface] = (sAgg.Won + wSvWon + lSvWon, sAgg.Played + wSvpt + lSvpt);

                // Vinnare: servar wSvpt (vinner wSvWon), returnerar lSvpt (vinner lSvpt - lSvWon)
                AddPlayerMatch(playerMap, winner, surface, wSvpt, wSvWon, lSvpt, lSvpt - lSvWon);
                // Förlorare: servar lSvpt (vinner lSvWon), returnerar wSvpt (vinner wSvpt - wSvWon)
                AddPlayerMatch(playerMap, loser, surface, lSvpt, lSvWon, wSvpt, wSvpt - wSvWon);
            }
        }

        var tourAvg = new TennisTourAverages
        {
            OverallServeWinPct = totalSvPlayed > 0 ? (double)totalSvWon / totalSvPlayed : 0.635
        };

        foreach (var kvp in surfSvPts)
        {
            if (kvp.Value.Played > 0)
                tourAvg.ServeWinPctBySurface[kvp.Key] = (double)kvp.Value.Won / kvp.Value.Played;
        }

        var players = playerMap.Values
            .Where(p => p.Overall.Matches >= 3)
            .OrderBy(p => p.Name)
            .ToList();

        return (players, tourAvg, matchCount);
    }

    private static void AddPlayerMatch(
        Dictionary<string, TennisPlayerStats> map,
        string name,
        string surface,
        int svPlayed, int svWon,
        int retPlayed, int retWon)
    {
        if (!map.TryGetValue(name, out var player))
        {
            player = new TennisPlayerStats { Name = name };
            map[name] = player;
        }

        void Update(SurfaceServeStats s)
        {
            s.Matches++;
            s.ServePointsPlayed += svPlayed;
            s.ServePointsWon += svWon;
            s.ReturnPointsPlayed += retPlayed;
            s.ReturnPointsWon += retWon;
        }

        Update(player.Overall);
        Update(player.GetOrCreateSurface(surface));
    }

    private static string NormalizeSurface(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Hard";
        return raw.Trim().ToLowerInvariant() switch
        {
            "clay" => "Clay",
            "grass" => "Grass",
            "carpet" => "Hard",
            _ => "Hard"
        };
    }

    private static string GetStr(List<string> cols, int idx) =>
        idx >= 0 && idx < cols.Count ? cols[idx].Trim() : "";

    private static int GetInt(List<string> cols, int idx) =>
        int.TryParse(GetStr(cols, idx), NumberStyles.Any, CultureInfo.InvariantCulture, out int val) ? val : 0;

    private static List<string> SplitCsvLine(string line)
    {
        var result = new List<string>();
        bool inQuotes = false;
        int start = 0;

        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"') inQuotes = !inQuotes;
            else if (line[i] == ',' && !inQuotes)
            {
                result.Add(line[start..i].Trim().Trim('"'));
                start = i + 1;
            }
        }
        result.Add(line[start..].Trim().Trim('"'));
        return result;
    }
}