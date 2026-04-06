using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ServerHealthAudit.Models;

namespace ServerHealthAudit.Services;

/// <summary>
/// Generates HTML and PDF performance reports.
/// </summary>
public sealed class ReportService : IReportService
{
    static ReportService()
    {
        // Set QuestPDF licence to Community (free for open-source / internal tools)
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public Task<string> GenerateHtmlReportAsync(IReadOnlyList<MetricRecord> history, SystemMetrics? current)
    {
        var sb = new StringBuilder();
        var generated = DateTime.Now;

        double avgCpu = history.Any() ? history.Average(r => r.CpuUsagePercent) : 0;
        double maxCpu = history.Any() ? history.Max(r => r.CpuUsagePercent) : 0;
        double avgRam = history.Any() ? history.Average(r => r.RamUsagePercent) : 0;
        double maxRam = history.Any() ? history.Max(r => r.RamUsagePercent) : 0;
        int avgHealth = history.Any() ? (int)history.Average(r => r.HealthScore) : 100;

        sb.AppendLine("<!DOCTYPE html><html lang=\"en\"><head>");
        sb.AppendLine("<meta charset=\"UTF-8\">");
        sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        sb.AppendLine("<title>Server Health Audit Report</title>");
        sb.AppendLine("<style>");
        sb.AppendLine(EmbeddedCss());
        sb.AppendLine("</style></head><body>");

        sb.AppendLine("<div class=\"container\">");
        sb.AppendLine("<header><h1>🖥️ Server Health Audit Report</h1>");
        sb.AppendLine($"<p class=\"subtitle\">Generated on {generated:dddd, MMMM d, yyyy} at {generated:HH:mm:ss}</p></header>");

        // Summary cards
        sb.AppendLine("<section class=\"cards\">");
        AddCard(sb, "CPU Avg", $"{avgCpu:F1}%", GetClass(avgCpu, 80, 60));
        AddCard(sb, "CPU Max", $"{maxCpu:F1}%", GetClass(maxCpu, 80, 60));
        AddCard(sb, "RAM Avg", $"{avgRam:F1}%", GetClass(avgRam, 85, 65));
        AddCard(sb, "RAM Max", $"{maxRam:F1}%", GetClass(maxRam, 85, 65));
        AddCard(sb, "Health Score", $"{avgHealth}/100", avgHealth > 75 ? "good" : avgHealth > 50 ? "warn" : "crit");
        sb.AppendLine("</section>");

        // Current snapshot
        if (current != null)
        {
            sb.AppendLine("<section><h2>Current Snapshot</h2><table class=\"metrics-table\">");
            sb.AppendLine("<tr><th>Metric</th><th>Value</th></tr>");
            sb.AppendLine($"<tr><td>CPU Usage</td><td>{current.CpuUsagePercent:F1}%</td></tr>");
            sb.AppendLine($"<tr><td>RAM Usage</td><td>{current.RamUsagePercent:F1}% ({FormatBytes(current.UsedRamBytes)} / {FormatBytes(current.TotalRamBytes)})</td></tr>");
            sb.AppendLine($"<tr><td>Health Score</td><td>{current.HealthScore}/100</td></tr>");
            sb.AppendLine("</table></section>");

            if (current.Disks.Any())
            {
                sb.AppendLine("<section><h2>Disk Usage</h2><table class=\"metrics-table\">");
                sb.AppendLine("<tr><th>Drive</th><th>Used</th><th>Free</th><th>Total</th><th>Usage %</th></tr>");
                foreach (var d in current.Disks)
                    sb.AppendLine($"<tr><td>{d.Name}</td><td>{d.UsedDisplay}</td><td>{d.FreeDisplay}</td><td>{d.TotalDisplay}</td><td>{d.UsagePercent:F1}%</td></tr>");
                sb.AppendLine("</table></section>");
            }

            if (current.TopProcesses.Any())
            {
                sb.AppendLine("<section><h2>Top Processes</h2><table class=\"metrics-table\">");
                sb.AppendLine("<tr><th>PID</th><th>Name</th><th>CPU %</th><th>Memory</th></tr>");
                foreach (var p in current.TopProcesses.Take(10))
                    sb.AppendLine($"<tr><td>{p.Id}</td><td>{System.Net.WebUtility.HtmlEncode(p.Name)}</td><td>{p.CpuUsagePercent:F1}%</td><td>{p.WorkingSetDisplay}</td></tr>");
                sb.AppendLine("</table></section>");
            }
        }

        // History table (last 20)
        if (history.Any())
        {
            sb.AppendLine("<section><h2>Historical Data (Recent 20 Records)</h2><table class=\"metrics-table\">");
            sb.AppendLine("<tr><th>Timestamp</th><th>CPU %</th><th>RAM %</th><th>Health</th></tr>");
            foreach (var r in history.TakeLast(20))
                sb.AppendLine($"<tr><td>{r.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss}</td><td>{r.CpuUsagePercent:F1}%</td><td>{r.RamUsagePercent:F1}%</td><td>{r.HealthScore}</td></tr>");
            sb.AppendLine("</table></section>");
        }

        sb.AppendLine("<footer><p>ServerHealthAudit &copy; " + DateTime.Now.Year + "</p></footer>");
        sb.AppendLine("</div></body></html>");

        return Task.FromResult(sb.ToString());
    }

    public Task<byte[]> GeneratePdfReportAsync(IReadOnlyList<MetricRecord> history, SystemMetrics? current)
    {
        var generated = DateTime.Now;
        double avgCpu = history.Any() ? history.Average(r => r.CpuUsagePercent) : 0;
        double avgRam = history.Any() ? history.Average(r => r.RamUsagePercent) : 0;
        int avgHealth = history.Any() ? (int)history.Average(r => r.HealthScore) : 100;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(t => t.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text("🖥️ Server Health Audit Report")
                        .FontSize(20).Bold().FontColor(Colors.Blue.Darken2);
                    col.Item().Text($"Generated: {generated:dddd, MMMM d, yyyy} at {generated:HH:mm:ss}")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingVertical(4).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().Column(col =>
                {
                    // Summary section
                    col.Item().PaddingBottom(8).Text("Summary Statistics")
                        .FontSize(14).Bold().FontColor(Colors.Blue.Darken1);

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(2);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Background(Colors.Blue.Darken2).Padding(5)
                                .Text("Metric").FontColor(Colors.White).Bold();
                            h.Cell().Background(Colors.Blue.Darken2).Padding(5)
                                .Text("Value").FontColor(Colors.White).Bold();
                        });

                        AddPdfRow(table, "Average CPU Usage", $"{avgCpu:F1}%");
                        AddPdfRow(table, "Average RAM Usage", $"{avgRam:F1}%");
                        AddPdfRow(table, "Average Health Score", $"{avgHealth}/100");
                        if (current != null)
                        {
                            AddPdfRow(table, "Current CPU", $"{current.CpuUsagePercent:F1}%");
                            AddPdfRow(table, "Current RAM", $"{current.RamUsagePercent:F1}%");
                            AddPdfRow(table, "Total RAM", FormatBytes(current.TotalRamBytes));
                        }
                    });

                    // Disk section
                    if (current?.Disks.Any() == true)
                    {
                        col.Item().PaddingTop(16).PaddingBottom(8).Text("Disk Usage")
                            .FontSize(14).Bold().FontColor(Colors.Blue.Darken1);

                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(2);
                                c.RelativeColumn(2);
                                c.RelativeColumn(2);
                                c.RelativeColumn(2);
                                c.RelativeColumn(1);
                            });
                            table.Header(h =>
                            {
                                foreach (var header in new[] { "Drive", "Used", "Free", "Total", "%" })
                                    h.Cell().Background(Colors.Blue.Darken2).Padding(5)
                                        .Text(header).FontColor(Colors.White).Bold();
                            });
                            bool alt = false;
                            foreach (var d in current.Disks)
                            {
                                var bg = alt ? Colors.Grey.Lighten4 : Colors.White;
                                alt = !alt;
                                foreach (var val in new[] { d.Name, d.UsedDisplay, d.FreeDisplay, d.TotalDisplay, $"{d.UsagePercent:F1}%" })
                                    table.Cell().Background(bg).Padding(5).Text(val);
                            }
                        });
                    }

                    // Process section
                    if (current?.TopProcesses.Any() == true)
                    {
                        col.Item().PaddingTop(16).PaddingBottom(8).Text("Top Processes")
                            .FontSize(14).Bold().FontColor(Colors.Blue.Darken1);

                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(50);
                                c.RelativeColumn(4);
                                c.RelativeColumn(2);
                                c.RelativeColumn(2);
                            });
                            table.Header(h =>
                            {
                                foreach (var header in new[] { "PID", "Name", "CPU %", "Memory" })
                                    h.Cell().Background(Colors.Blue.Darken2).Padding(5)
                                        .Text(header).FontColor(Colors.White).Bold();
                            });
                            bool alt = false;
                            foreach (var p in current.TopProcesses.Take(10))
                            {
                                var bg = alt ? Colors.Grey.Lighten4 : Colors.White;
                                alt = !alt;
                                foreach (var val in new[] { p.Id.ToString(), p.Name, $"{p.CpuUsagePercent:F1}%", p.WorkingSetDisplay })
                                    table.Cell().Background(bg).Padding(5).Text(val);
                            }
                        });
                    }

                    // History section
                    if (history.Any())
                    {
                        col.Item().PaddingTop(16).PaddingBottom(8).Text("Historical Records (Recent 20)")
                            .FontSize(14).Bold().FontColor(Colors.Blue.Darken1);

                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(3);
                                c.RelativeColumn(2);
                                c.RelativeColumn(2);
                                c.RelativeColumn(1);
                            });
                            table.Header(h =>
                            {
                                foreach (var header in new[] { "Timestamp", "CPU %", "RAM %", "Health" })
                                    h.Cell().Background(Colors.Blue.Darken2).Padding(5)
                                        .Text(header).FontColor(Colors.White).Bold();
                            });
                            bool alt = false;
                            foreach (var r in history.TakeLast(20))
                            {
                                var bg = alt ? Colors.Grey.Lighten4 : Colors.White;
                                alt = !alt;
                                foreach (var val in new[]
                                {
                                    r.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
                                    $"{r.CpuUsagePercent:F1}%",
                                    $"{r.RamUsagePercent:F1}%",
                                    r.HealthScore.ToString()
                                })
                                    table.Cell().Background(bg).Padding(5).Text(val);
                            }
                        });
                    }
                });

                page.Footer().AlignCenter()
                    .Text($"ServerHealthAudit © {DateTime.Now.Year} | Page {{page}} of {{totalPages}}")
                    .FontSize(8).FontColor(Colors.Grey.Darken1);
            });
        });

        var bytes = document.GeneratePdf();
        return Task.FromResult(bytes);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void AddCard(StringBuilder sb, string label, string value, string cssClass)
        => sb.AppendLine($"<div class=\"card {cssClass}\"><div class=\"card-value\">{value}</div><div class=\"card-label\">{label}</div></div>");

    private static void AddPdfRow(TableDescriptor table, string label, string value)
    {
        table.Cell().Padding(5).Text(label);
        table.Cell().Padding(5).Text(value);
    }

    private static string GetClass(double v, double critThreshold, double warnThreshold)
        => v >= critThreshold ? "crit" : v >= warnThreshold ? "warn" : "good";

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1_073_741_824) return $"{bytes / 1_073_741_824.0:F1} GB";
        if (bytes >= 1_048_576) return $"{bytes / 1_048_576.0:F1} MB";
        return $"{bytes / 1_024.0:F1} KB";
    }

    private static string EmbeddedCss() => """
        * { box-sizing: border-box; margin: 0; padding: 0; }
        body { font-family: 'Segoe UI', sans-serif; background: #1e1e2e; color: #cdd6f4; }
        .container { max-width: 1100px; margin: 0 auto; padding: 32px 24px; }
        header { margin-bottom: 32px; }
        header h1 { font-size: 2rem; color: #89b4fa; }
        .subtitle { color: #a6adc8; margin-top: 6px; }
        h2 { font-size: 1.25rem; color: #89b4fa; margin: 24px 0 12px; }
        .cards { display: flex; flex-wrap: wrap; gap: 16px; margin-bottom: 24px; }
        .card { flex: 1; min-width: 140px; background: #313244; border-radius: 12px;
                padding: 20px; text-align: center; border-top: 4px solid #585b70; }
        .card.good { border-top-color: #a6e3a1; }
        .card.warn { border-top-color: #f9e2af; }
        .card.crit { border-top-color: #f38ba8; }
        .card-value { font-size: 2rem; font-weight: 700; color: #cdd6f4; }
        .card.good .card-value { color: #a6e3a1; }
        .card.warn .card-value { color: #f9e2af; }
        .card.crit .card-value { color: #f38ba8; }
        .card-label { font-size: 0.85rem; color: #a6adc8; margin-top: 4px; }
        section { margin-bottom: 24px; }
        .metrics-table { width: 100%; border-collapse: collapse; background: #313244; border-radius: 8px; overflow: hidden; }
        .metrics-table th { background: #1e66f5; color: #fff; padding: 10px 14px; text-align: left; font-size: 0.85rem; }
        .metrics-table td { padding: 9px 14px; border-bottom: 1px solid #45475a; font-size: 0.9rem; }
        .metrics-table tr:last-child td { border-bottom: none; }
        .metrics-table tr:nth-child(even) td { background: #282a36; }
        footer { margin-top: 40px; text-align: center; color: #585b70; font-size: 0.85rem; padding-top: 16px;
                 border-top: 1px solid #313244; }
        """;
}
