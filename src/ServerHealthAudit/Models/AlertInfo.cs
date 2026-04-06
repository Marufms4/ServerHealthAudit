namespace ServerHealthAudit.Models;

public enum AlertSeverity
{
    Info,
    Warning,
    Critical
}

/// <summary>
/// Represents a threshold-based alert triggered during monitoring.
/// </summary>
public class AlertInfo
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public AlertSeverity Severity { get; set; }
    public bool IsRead { get; set; }
}
