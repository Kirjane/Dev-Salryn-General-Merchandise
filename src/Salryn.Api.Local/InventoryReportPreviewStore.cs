using Salryn.Core.Services.Reports;

namespace Salryn.Api.Local;

public sealed class InventoryReportPreviewStore
{
    private readonly object _gate = new();

    private readonly Dictionary<
        (string SessionId, string Hash), Entry> _entries = new();

    private readonly Func<DateTimeOffset> _clock;
    private readonly int _capacity;

    private static readonly TimeSpan Lifetime =
        TimeSpan.FromMinutes(10);

    public InventoryReportPreviewStore(
        Func<DateTimeOffset>? clock = null,
        int capacity = 8)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _capacity = capacity;
    }

    public void Remember(
        string sessionId,
        ProductionReportDatasetRequest request,
        ProductionReportDatasetEnvelope dataset)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        lock (_gate)
        {
            var now = _clock();

            RemoveExpired(now);

            var key = (sessionId, dataset.DatasetSha256);

            if (!_entries.ContainsKey(key) &&
                _entries.Count >= _capacity)
            {
                var oldest = _entries.MinBy(
                    pair => pair.Value.ExpiresAt);

                _entries.Remove(oldest.Key);
            }

            _entries[key] = new Entry(
                request,
                dataset,
                now.Add(Lifetime));
        }
    }

    public ProductionReportDatasetEnvelope? Find(
        string sessionId,
        string hash,
        ProductionReportDatasetRequest request)
    {
        lock (_gate)
        {
            RemoveExpired(_clock());

            if (!_entries.TryGetValue(
                (sessionId, hash), out var entry))
            {
                return null;
            }

            return entry.Request == request
                ? entry.Dataset
                : null;
        }
    }

    private void RemoveExpired(DateTimeOffset now)
    {
        foreach (var key in _entries
            .Where(pair => pair.Value.ExpiresAt <= now)
            .Select(pair => pair.Key)
            .ToArray())
        {
            _entries.Remove(key);
        }
    }

    private sealed record Entry(
        ProductionReportDatasetRequest Request,
        ProductionReportDatasetEnvelope Dataset,
        DateTimeOffset ExpiresAt);
}
