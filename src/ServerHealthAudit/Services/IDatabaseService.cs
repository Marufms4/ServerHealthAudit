using ServerHealthAudit.Models;

namespace ServerHealthAudit.Services;

/// <summary>
/// Contract for persisting and retrieving historical metric records.
/// </summary>
public interface IDatabaseService : IDisposable
{
    Task InitializeAsync();
    Task SaveMetricAsync(SystemMetrics metrics);
    Task<IReadOnlyList<MetricRecord>> GetHistoryAsync(DateTime from, DateTime to);
    Task<IReadOnlyList<MetricRecord>> GetRecentAsync(int count);
}
