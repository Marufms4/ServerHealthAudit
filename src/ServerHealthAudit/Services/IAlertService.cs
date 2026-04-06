using ServerHealthAudit.Models;

namespace ServerHealthAudit.Services;

/// <summary>
/// Contract for threshold-based alert generation.
/// </summary>
public interface IAlertService
{
    event EventHandler<AlertInfo>? AlertTriggered;
    IReadOnlyList<AlertInfo> ActiveAlerts { get; }
    void Evaluate(SystemMetrics metrics);
    void DismissAlert(Guid id);
    void ClearAll();

    double CpuThreshold { get; set; }
    double RamThreshold { get; set; }
    double DiskThreshold { get; set; }
}
