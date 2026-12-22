using BetterValue.Models;

namespace BetterValue.Service;

public sealed class MatchInsightSession
{
    private readonly MatchInsightService _insightService;
    private int _requestVersion;

    public MatchInsightSession(MatchInsightService insightService)
    {
        _insightService = insightService;
    }

    public bool IsLoading { get; private set; }
    public string? ErrorMessage { get; private set; }
    public MatchInsightResponse? Insight { get; private set; }

    public void Reset()
    {
        _requestVersion++;
        IsLoading = false;
        ErrorMessage = null;
        Insight = null;
    }

    public async Task RunAsync(
        MatchInsightRequest request,
        Func<Task>? onStateChanged = null,
        CancellationToken cancellationToken = default)
    {
        int version = ++_requestVersion;
        IsLoading = true;
        ErrorMessage = null;

        if (onStateChanged is not null)
            await onStateChanged();

        try
        {
            var result = await _insightService.GetInsightAsync(request);
            if (version != _requestVersion || cancellationToken.IsCancellationRequested)
                return;

            if (result.IsSuccess && result.Insight is not null)
            {
                Insight = result.Insight;
            }
            else
            {
                ErrorMessage = result.ErrorMessage ?? "Kunde inte hämta AI-förklaring.";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Avbrutet anrop ignoreras
        }
        catch (Exception ex)
        {
            if (version == _requestVersion)
                ErrorMessage = $"Kunde inte hämta AI-analys: {ex.Message}";
        }
        finally
        {
            if (version == _requestVersion)
                IsLoading = false;

            if (onStateChanged is not null)
                await onStateChanged();
        }
    }
}