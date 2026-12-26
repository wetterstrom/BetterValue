using System.Net.Http.Json;
using System.Text.Json;
using BetterValue.Models;

namespace BetterValue.Service;

public sealed record MatchInsightResult(
    bool IsSuccess,
    MatchInsightResponse? Insight,
    string? ErrorMessage
);

public sealed class MatchInsightService
{
    private readonly HttpClient _http;

    public MatchInsightService(HttpClient http)
    {
        _http = http;
    }

    public async Task<MatchInsightResult> GetInsightAsync(
        MatchInsightRequest request,
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.PostAsJsonAsync("api/match-insight", request, ct);

            if (!response.IsSuccessStatusCode)
            {
                return new MatchInsightResult(
                    false,
                    null,
                    $"AI-tjänsten svarade med status {(int)response.StatusCode}."
                );
            }

            var wire = await response.Content.ReadFromJsonAsync<WireMatchInsightResponse>(cancellationToken: ct);
            if (wire is null)
            {
                return new MatchInsightResult(false, null, "Kunde inte tolka AI-svaret.");
            }

            var factors = new List<InsightKeyFactor>();
            if (wire.KeyFactors is not null)
            {
                foreach (var item in wire.KeyFactors)
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        var text = item.GetString();
                        if (!string.IsNullOrWhiteSpace(text))
                            factors.Add(new InsightKeyFactor("Analys", text));
                    }
                    else if (item.ValueKind == JsonValueKind.Object)
                    {
                        var category = TryGetString(item, "category")
                                       ?? TryGetString(item, "Category")
                                       ?? "Analys";
                        var text = TryGetString(item, "text")
                                   ?? TryGetString(item, "Text")
                                   ?? string.Empty;

                        if (!string.IsNullOrWhiteSpace(text))
                            factors.Add(new InsightKeyFactor(category, text));
                    }
                }
            }

            var insight = new MatchInsightResponse(
                Headline: wire.Headline ?? string.Empty,
                Pick: wire.Pick ?? string.Empty,
                KeyFactors: factors,
                Caveat: wire.Caveat ?? string.Empty
            );

            return new MatchInsightResult(true, insight, null);
        }
        catch (OperationCanceledException)
        {
            return new MatchInsightResult(false, null, "Begäran avbröts.");
        }
        catch (Exception ex)
        {
            return new MatchInsightResult(false, null, $"Nätverksfel: {ex.Message}");
        }
    }

    private static string? TryGetString(JsonElement obj, string propertyName)
    {
        if (!obj.TryGetProperty(propertyName, out var prop) || prop.ValueKind != JsonValueKind.String)
            return null;
        return prop.GetString();
    }

    private sealed record WireMatchInsightResponse(
        string? Headline,
        string? Pick,
        List<JsonElement>? KeyFactors,
        string? Caveat
    );
}