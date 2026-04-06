namespace ServerHealthAudit.Models;

/// <summary>
/// Network adapter usage information.
/// </summary>
public class NetworkInfo
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public long BytesSentPerSecond { get; set; }
    public long BytesReceivedPerSecond { get; set; }
    public long TotalBytesSent { get; set; }
    public long TotalBytesReceived { get; set; }
    public bool IsActive { get; set; }

    public string SendRateDisplay => $"{FormatRate(BytesSentPerSecond)}/s ↑";
    public string ReceiveRateDisplay => $"{FormatRate(BytesReceivedPerSecond)}/s ↓";

    private static string FormatRate(long bytesPerSec)
    {
        if (bytesPerSec >= 1_073_741_824) return $"{bytesPerSec / 1_073_741_824.0:F1} GB";
        if (bytesPerSec >= 1_048_576) return $"{bytesPerSec / 1_048_576.0:F1} MB";
        if (bytesPerSec >= 1_024) return $"{bytesPerSec / 1_024.0:F1} KB";
        return $"{bytesPerSec} B";
    }
}
