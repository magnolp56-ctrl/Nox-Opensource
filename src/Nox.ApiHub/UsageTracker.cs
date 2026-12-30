using System.Collections.Concurrent;
using Nox.Contracts.Intelligence;

namespace Nox.ApiHub;

public sealed record ProviderUsageSummary(string ProviderId, int Requests, int PromptTokens, int CompletionTokens, decimal EstimatedCostUsd);

/// <summary>
/// Transparente Nachverfolgung von Anfragen, Token-Verbrauch, Tageslimits und
/// geschätzten Kosten pro Provider (ausdrücklich unterschieden von echten Abrechnungsdaten!).
/// </summary>
public sealed class UsageTracker
{
    private readonly ConcurrentQueue<UsageRecord> _records = new();

    public void Record(UsageRecord record)
    {
        _records.Enqueue(record);
        while (_records.Count > 2000 && _records.TryDequeue(out _))
        {
        }
    }

    public int TotalRequestsToday() =>
        _records.Count(r => r.TimestampUtc.UtcDateTime.Date == DateTime.UtcNow.Date);

    public int TotalPromptTokensToday() =>
        _records.Where(r => r.TimestampUtc.UtcDateTime.Date == DateTime.UtcNow.Date).Sum(r => r.PromptTokens);

    public int TotalCompletionTokensToday() =>
        _records.Where(r => r.TimestampUtc.UtcDateTime.Date == DateTime.UtcNow.Date).Sum(r => r.CompletionTokens);

    public int TotalTokensToday() => TotalPromptTokensToday() + TotalCompletionTokensToday();

    public decimal TotalEstimatedCostToday(string? providerId = null)
    {
        DateTime today = DateTime.UtcNow.Date;
        return _records
            .Where(r => r.TimestampUtc.UtcDateTime.Date == today &&
                        (providerId is null || string.Equals(r.ProviderId, providerId, StringComparison.OrdinalIgnoreCase)))
            .Sum(r => r.EstimatedCostUsd);
    }

    public bool IsWithinDailyLimit(AiProviderConfig config, int globalDailyTokenLimit = 0, double globalDailyCostLimitUsd = 0.0)
    {
        if (config.IsLocal)
        {
            return true;
        }

        if (globalDailyTokenLimit > 0 && TotalTokensToday() >= globalDailyTokenLimit)
        {
            return false;
        }

        if (globalDailyCostLimitUsd > 0 && TotalEstimatedCostToday() >= (decimal)globalDailyCostLimitUsd)
        {
            return false;
        }

        if (config.MaxCostUsdPerDay > 0 && TotalEstimatedCostToday(config.Id) >= (decimal)config.MaxCostUsdPerDay)
        {
            return false;
        }

        return true;
    }

    public IReadOnlyList<ProviderUsageSummary> GetTodayBreakdown()
    {
        DateTime today = DateTime.UtcNow.Date;
        return _records
            .Where(r => r.TimestampUtc.UtcDateTime.Date == today)
            .GroupBy(r => r.ProviderId, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProviderUsageSummary(
                g.Key,
                g.Count(),
                g.Sum(x => x.PromptTokens),
                g.Sum(x => x.CompletionTokens),
                g.Sum(x => x.EstimatedCostUsd)))
            .OrderByDescending(x => x.PromptTokens + x.CompletionTokens)
            .ToList();
    }

    public IReadOnlyList<UsageRecord> GetRecent(int maxCount = 50) =>
        _records.Reverse().Take(Math.Clamp(maxCount, 1, 500)).ToList();
}
