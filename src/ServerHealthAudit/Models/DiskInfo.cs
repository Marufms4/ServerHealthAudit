namespace ServerHealthAudit.Models;

/// <summary>
/// Disk drive usage information.
/// </summary>
public class DiskInfo
{
    public string Name { get; set; } = string.Empty;
    public string VolumeLabel { get; set; } = string.Empty;
    public string DriveType { get; set; } = string.Empty;
    public long TotalBytes { get; set; }
    public long FreeBytes { get; set; }
    public long UsedBytes => TotalBytes - FreeBytes;
    public double UsagePercent => TotalBytes > 0 ? (UsedBytes / (double)TotalBytes) * 100.0 : 0;
    public string TotalDisplay => FormatBytes(TotalBytes);
    public string UsedDisplay => FormatBytes(UsedBytes);
    public string FreeDisplay => FormatBytes(FreeBytes);

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1_099_511_627_776) return $"{bytes / 1_099_511_627_776.0:F1} TB";
        if (bytes >= 1_073_741_824) return $"{bytes / 1_073_741_824.0:F1} GB";
        if (bytes >= 1_048_576) return $"{bytes / 1_048_576.0:F1} MB";
        return $"{bytes / 1_024.0:F1} KB";
    }
}
