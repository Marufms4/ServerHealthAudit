namespace ServerHealthAudit.Models;

/// <summary>
/// Information about a running process.
/// </summary>
public class ProcessInfo
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double CpuUsagePercent { get; set; }
    public long WorkingSetBytes { get; set; }
    public string WorkingSetDisplay => FormatBytes(WorkingSetBytes);

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1_073_741_824) return $"{bytes / 1_073_741_824.0:F1} GB";
        if (bytes >= 1_048_576) return $"{bytes / 1_048_576.0:F1} MB";
        if (bytes >= 1_024) return $"{bytes / 1_024.0:F1} KB";
        return $"{bytes} B";
    }
}
