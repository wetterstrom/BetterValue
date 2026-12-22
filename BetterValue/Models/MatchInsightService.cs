using System.Net.Http.Json;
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

            var insight = await response.Content.ReadFromJsonAsync<MatchInsightResponse>(cancellationToken: ct);
            if (insight is null)
            {
                return new MatchInsightResult(false, null, "Kunde inte tolka AI-svaret.");
            }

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
}