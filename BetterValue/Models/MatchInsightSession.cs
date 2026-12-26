using BetterValue.Models;

namespace BetterValue.Service;

public sealed class MatchInsightSession
{
    private readonly MatchInsightService _insightService;
    private readonly Dictionary<string, MatchInsightResponse> _cache = new();
    private readonly Dictionary<string, bool> _usedExtraContext = new();

    public MatchInsightSession(MatchInsightService insightService)
    {
        _insightService = insightService;
    }

    public MatchInsightResponse? Insight { get; private set; }
    public bool IsLoading { get; private set; }
    public string? ErrorMessage { get; private set; }
    public bool UsedExtraContext { get; private set; }
    public string? ActiveKey { get; private set; }

    public static string BuildKey(MatchInsightRequest req)
    {
        var extra = string.IsNullOrWhiteSpace(req.ExtraContext) ? "NOCTX" : "CTX";
        var total = req.ExpectedTotal?.ToString("F2") ?? "NA";
        var over = req.OverProb?.ToString("F3") ?? "-";
        var under = req.UnderProb?.ToString("F3") ?? "-";

        return $"{req.Sport}|{req.HomeTeam}|{req.AwayTeam}|{req.HomeWinProb:F3}|{req.AwayWinProb:F3}|{req.DrawProb?.ToString("F3") ?? "-"}|{req.TotalLineLabel}|{total}|{over}|{under}|{extra}";
    }

    public bool TryRestore(MatchInsightRequest req)
    {
        var key = BuildKey(req);
        if (_cache.TryGetValue(key, out var cached))
        {
            ActiveKey = key;
            Insight = cached;
            UsedExtraContext = _usedExtraContext.GetValueOrDefault(key);
            ErrorMessage = null;
            return true;
        }
        return false;
    }

    public void Reset()
    {
        ActiveKey = null;
        Insight = null;
        ErrorMessage = null;
        UsedExtraContext = false;
    }

    public async Task RunAsync(
        MatchInsightRequest request,
        Func<Task> onStateChanged,
        bool forceRefresh = false,
        CancellationToken ct = default)
    {
        var key = BuildKey(request);
        ActiveKey = key;
        UsedExtraContext = !string.IsNullOrWhiteSpace(request.ExtraContext);

        if (!forceRefresh && _cache.TryGetValue(key, out var cached))
        {
            Insight = cached;
            ErrorMessage = null;
            await onStateChanged();
            return;
        }

        IsLoading = true;
        ErrorMessage = null;
        await onStateChanged();

        try
        {
            var result = await _insightService.GetInsightAsync(request, ct);

            if (!result.IsSuccess || result.Insight is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Inget svar mottogs av AI-tjänsten.";
                return;
            }

            _cache[key] = result.Insight;
            _usedExtraContext[key] = UsedExtraContext;
            Insight = result.Insight;
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "Begäran avbröts.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Nätverksfel: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
            await onStateChanged();
        }
    }
}