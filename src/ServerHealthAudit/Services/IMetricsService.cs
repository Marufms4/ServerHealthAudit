using ServerHealthAudit.Models;

namespace ServerHealthAudit.Services;

/// <summary>
/// Contract for collecting real-time system performance metrics.
/// </summary>
public interface IMetricsService : IDisposable
{
    /// <summary>
    /// Raised every time a new metrics snapshot is collected.
    /// </summary>
    event EventHandler<SystemMetrics>? MetricsUpdated;

    /// <summary>
    /// Starts polling metrics at the given interval (default 1 second).
    /// </summary>
    void StartMonitoring(int intervalMs = 1000);

    /// <summary>
    /// Stops the polling loop.
    /// </summary>
    void StopMonitoring();

    bool IsMonitoring { get; }

    /// <summary>
    /// Returns the most recently collected snapshot.
    /// </summary>
    SystemMetrics? Current { get; }

    /// <summary>
    /// Returns rolling history (last N snapshots).
    /// </summary>
    IReadOnlyList<SystemMetrics> History { get; }
}
