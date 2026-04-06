namespace ServerHealthAudit.Models;

/// <summary>
/// Snapshot of all system metrics collected at a single point in time.
/// </summary>
public class SystemMetrics
{
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public double CpuUsagePercent { get; set; }
    public double RamUsagePercent { get; set; }
    public long TotalRamBytes { get; set; }
    public long UsedRamBytes { get; set; }
    public List<DiskInfo> Disks { get; set; } = new();
    public List<NetworkInfo> NetworkAdapters { get; set; } = new();
    public List<ProcessInfo> TopProcesses { get; set; } = new();

    /// <summary>
    /// Composite health score 0–100. Higher is healthier.
    /// </summary>
    public int HealthScore { get; set; }
}
