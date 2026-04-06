namespace ServerHealthAudit.Models;

/// <summary>
/// A historical metric record stored in SQLite.
/// </summary>
public class MetricRecord
{
    public long Id { get; set; }
    public DateTime Timestamp { get; set; }
    public double CpuUsagePercent { get; set; }
    public double RamUsagePercent { get; set; }
    public long UsedRamBytes { get; set; }
    public long TotalRamBytes { get; set; }
    public int HealthScore { get; set; }
}
