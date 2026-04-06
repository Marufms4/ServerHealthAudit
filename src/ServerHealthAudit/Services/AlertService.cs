using System.Collections.Concurrent;
using ServerHealthAudit.Models;

namespace ServerHealthAudit.Services;

/// <summary>
/// Evaluates metrics against configurable thresholds and raises alerts.
/// Implements cool-down per alert type to avoid notification spam.
/// </summary>
public sealed class AlertService : IAlertService
{
    private const double DefaultCpuThreshold = 80.0;
    private const double DefaultRamThreshold = 85.0;
    private const double DefaultDiskThreshold = 90.0;
    private static readonly TimeSpan CoolDown = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<string, DateTime> _lastFired = new();
    private readonly ConcurrentDictionary<Guid, AlertInfo> _activeAlerts = new();

    public event EventHandler<AlertInfo>? AlertTriggered;

    public double CpuThreshold { get; set; } = DefaultCpuThreshold;
    public double RamThreshold { get; set; } = DefaultRamThreshold;
    public double DiskThreshold { get; set; } = DefaultDiskThreshold;

    public IReadOnlyList<AlertInfo> ActiveAlerts =>
        _activeAlerts.Values.OrderByDescending(a => a.Timestamp).ToList().AsReadOnly();

    public void Evaluate(SystemMetrics metrics)
    {
        CheckThreshold("CPU", metrics.CpuUsagePercent, CpuThreshold,
            $"CPU usage is {metrics.CpuUsagePercent:F1}% (threshold: {CpuThreshold}%)",
            AlertSeverity.Warning);

        CheckThreshold("RAM", metrics.RamUsagePercent, RamThreshold,
            $"RAM usage is {metrics.RamUsagePercent:F1}% (threshold: {RamThreshold}%)",
            AlertSeverity.Warning);

        foreach (var disk in metrics.Disks)
        {
            CheckThreshold($"DISK_{disk.Name}", disk.UsagePercent, DiskThreshold,
                $"Disk {disk.Name} usage is {disk.UsagePercent:F1}% (threshold: {DiskThreshold}%)",
                AlertSeverity.Critical);
        }
    }

    private void CheckThreshold(string key, double value, double threshold, string message, AlertSeverity severity)
    {
        if (value < threshold) return;

        if (_lastFired.TryGetValue(key, out var last) && DateTime.Now - last < CoolDown)
            return;

        _lastFired[key] = DateTime.Now;

        var alert = new AlertInfo
        {
            Title = $"{key} High Usage",
            Message = message,
            Severity = severity
        };

        _activeAlerts[alert.Id] = alert;
        AlertTriggered?.Invoke(this, alert);
    }

    public void DismissAlert(Guid id)
    {
        if (_activeAlerts.TryRemove(id, out var alert))
            alert.IsRead = true;
    }

    public void ClearAll() => _activeAlerts.Clear();
}
