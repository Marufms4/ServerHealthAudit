using ServerHealthAudit.Models;

namespace ServerHealthAudit.Services;

/// <summary>
/// Contract for generating HTML and PDF reports from historical data.
/// </summary>
public interface IReportService
{
    Task<string> GenerateHtmlReportAsync(IReadOnlyList<MetricRecord> history, SystemMetrics? current);
    Task<byte[]> GeneratePdfReportAsync(IReadOnlyList<MetricRecord> history, SystemMetrics? current);
}
