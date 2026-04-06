using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using ServerHealthAudit.Models;
using ServerHealthAudit.Services;
using SkiaSharp;

namespace ServerHealthAudit.ViewModels;

/// <summary>
/// Primary ViewModel driving the main dashboard window.
/// Bridges the MetricsService, AlertService, DatabaseService, and ReportService.
/// </summary>
public sealed partial class MainViewModel : BaseViewModel
{
    private readonly IMetricsService _metricsService;
    private readonly IDatabaseService _dbService;
    private readonly IAlertService _alertService;
    private readonly IReportService _reportService;

    private int _dbSaveCounter;
    private const int DbSaveIntervalSeconds = 5;

    // ── Observable state ──────────────────────────────────────────────────────

    [ObservableProperty] private double _cpuUsage;
    [ObservableProperty] private double _ramUsage;
    [ObservableProperty] private long _usedRamBytes;
    [ObservableProperty] private long _totalRamBytes;
    [ObservableProperty] private int _healthScore = 100;
    [ObservableProperty] private string _healthLabel = "Excellent";
    [ObservableProperty] private string _cpuDisplay = "0%";
    [ObservableProperty] private string _ramDisplay = "0%";
    [ObservableProperty] private string _ramBytesDisplay = "0 / 0 GB";
    [ObservableProperty] private bool _isMonitoring;
    [ObservableProperty] private string _statusMessage = "Ready";
    [ObservableProperty] private string _monitorButtonText = "▶  Start";
    [ObservableProperty] private AlertInfo? _latestAlert;
    [ObservableProperty] private bool _hasAlert;
    [ObservableProperty] private string _alertBorderColor = "Transparent";
    [ObservableProperty] private string _cpuBarColor = "#4CAF50";
    [ObservableProperty] private string _ramBarColor = "#4CAF50";

    // Alert thresholds (bound to settings UI)
    [ObservableProperty] private double _cpuThreshold = 80;
    [ObservableProperty] private double _ramThreshold = 85;
    [ObservableProperty] private double _diskThreshold = 90;

    // ── Collections ───────────────────────────────────────────────────────────

    public ObservableCollection<ProcessInfo> Processes { get; } = new();
    public ObservableCollection<DiskInfo> Disks { get; } = new();
    public ObservableCollection<NetworkInfo> NetworkAdapters { get; } = new();
    public ObservableCollection<AlertInfo> Alerts { get; } = new();

    // ── Chart series ──────────────────────────────────────────────────────────

    public ObservableCollection<ISeries> CpuSeries { get; }
    public ObservableCollection<ISeries> RamSeries { get; }
    public Axis[] TimeAxis { get; }
    public Axis[] PercentAxis { get; }

    private readonly ObservableCollection<ObservableValue> _cpuValues = new();
    private readonly ObservableCollection<ObservableValue> _ramValues = new();

    // ── Commands ──────────────────────────────────────────────────────────────

    [RelayCommand]
    private void ToggleMonitoring()
    {
        if (IsMonitoring)
        {
            _metricsService.StopMonitoring();
            IsMonitoring = false;
            MonitorButtonText = "▶  Start";
            StatusMessage = "Monitoring stopped";
        }
        else
        {
            _metricsService.StartMonitoring();
            IsMonitoring = true;
            MonitorButtonText = "⏹  Stop";
            StatusMessage = "Monitoring active…";
        }
    }

    [RelayCommand]
    private async Task ExportHtmlAsync()
    {
        try
        {
            IsBusy = true;
            var history = await _dbService.GetRecentAsync(200);
            var html = await _reportService.GenerateHtmlReportAsync(history, _metricsService.Current);

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = $"ServerHealthReport_{DateTime.Now:yyyyMMdd_HHmmss}",
                DefaultExt = ".html",
                Filter = "HTML files|*.html|All files|*.*"
            };
            if (dialog.ShowDialog() == true)
            {
                await File.WriteAllTextAsync(dialog.FileName, html);
                StatusMessage = $"HTML report saved: {dialog.FileName}";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"HTML export failed: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        try
        {
            IsBusy = true;
            var history = await _dbService.GetRecentAsync(200);
            var pdf = await _reportService.GeneratePdfReportAsync(history, _metricsService.Current);

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = $"ServerHealthReport_{DateTime.Now:yyyyMMdd_HHmmss}",
                DefaultExt = ".pdf",
                Filter = "PDF files|*.pdf|All files|*.*"
            };
            if (dialog.ShowDialog() == true)
            {
                await File.WriteAllBytesAsync(dialog.FileName, pdf);
                StatusMessage = $"PDF report saved: {dialog.FileName}";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"PDF export failed: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void DismissAlert()
    {
        if (LatestAlert != null)
            _alertService.DismissAlert(LatestAlert.Id);
        HasAlert = false;
        LatestAlert = null;
    }

    [RelayCommand]
    private void ApplyThresholds()
    {
        _alertService.CpuThreshold = CpuThreshold;
        _alertService.RamThreshold = RamThreshold;
        _alertService.DiskThreshold = DiskThreshold;
        StatusMessage = "Alert thresholds updated";
    }

    [RelayCommand]
    private void ClearAllAlerts()
    {
        _alertService.ClearAll();
        Alerts.Clear();
        HasAlert = false;
        LatestAlert = null;
        StatusMessage = "All alerts cleared";
    }

    // ── Constructor ───────────────────────────────────────────────────────────

    public MainViewModel(
        IMetricsService metricsService,
        IDatabaseService dbService,
        IAlertService alertService,
        IReportService reportService)
    {
        _metricsService = metricsService;
        _dbService = dbService;
        _alertService = alertService;
        _reportService = reportService;

        Title = "Server Health Audit";

        // Pre-fill rolling chart history buffers
        for (int i = 0; i < 60; i++)
        {
            _cpuValues.Add(new ObservableValue(0));
            _ramValues.Add(new ObservableValue(0));
        }

        // LiveCharts series
        CpuSeries = new ObservableCollection<ISeries>
        {
            new LineSeries<ObservableValue>
            {
                Values = _cpuValues,
                Name = "CPU %",
                Stroke = new SolidColorPaint(SKColor.Parse("#7c3aed"), 2),
                GeometrySize = 0,
                Fill = new SolidColorPaint(SKColor.Parse("#7c3aed").WithAlpha(40)),
                LineSmoothness = 0.4
            }
        };

        RamSeries = new ObservableCollection<ISeries>
        {
            new LineSeries<ObservableValue>
            {
                Values = _ramValues,
                Name = "RAM %",
                Stroke = new SolidColorPaint(SKColor.Parse("#0ea5e9"), 2),
                GeometrySize = 0,
                Fill = new SolidColorPaint(SKColor.Parse("#0ea5e9").WithAlpha(40)),
                LineSmoothness = 0.4
            }
        };

        TimeAxis = new[]
        {
            new Axis
            {
                Labels = null,
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#94a3b8")),
                SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#334155"))
            }
        };

        PercentAxis = new[]
        {
            new Axis
            {
                MinLimit = 0,
                MaxLimit = 100,
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#94a3b8")),
                SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#334155"))
            }
        };

        // Wire up events
        _metricsService.MetricsUpdated += OnMetricsUpdated;
        _alertService.AlertTriggered += OnAlertTriggered;
    }

    // ── Initialise ────────────────────────────────────────────────────────────

    public async Task InitializeAsync()
    {
        await _dbService.InitializeAsync();
        _metricsService.StartMonitoring();
        IsMonitoring = true;
        MonitorButtonText = "⏹  Stop";
        StatusMessage = "Monitoring active…";
    }

    // ── Event handlers ────────────────────────────────────────────────────────

    private void OnMetricsUpdated(object? sender, SystemMetrics metrics)
    {
        // Must update UI on dispatcher thread
        Application.Current?.Dispatcher.Invoke(() => ApplyMetrics(metrics));
    }

    private void ApplyMetrics(SystemMetrics metrics)
    {
        CpuUsage = metrics.CpuUsagePercent;
        RamUsage = metrics.RamUsagePercent;
        UsedRamBytes = metrics.UsedRamBytes;
        TotalRamBytes = metrics.TotalRamBytes;
        HealthScore = metrics.HealthScore;
        HealthLabel = metrics.HealthScore switch
        {
            >= 90 => "Excellent",
            >= 75 => "Good",
            >= 55 => "Fair",
            >= 35 => "Poor",
            _ => "Critical"
        };
        CpuDisplay = $"{metrics.CpuUsagePercent:F1}%";
        RamDisplay = $"{metrics.RamUsagePercent:F1}%";
        RamBytesDisplay = $"{FormatBytes(metrics.UsedRamBytes)} / {FormatBytes(metrics.TotalRamBytes)}";

        CpuBarColor = GetBarColor(metrics.CpuUsagePercent, 80, 60);
        RamBarColor = GetBarColor(metrics.RamUsagePercent, 85, 65);

        // Rolling chart update – remove oldest, append newest
        _cpuValues.RemoveAt(0);
        _cpuValues.Add(new ObservableValue(metrics.CpuUsagePercent));
        _ramValues.RemoveAt(0);
        _ramValues.Add(new ObservableValue(metrics.RamUsagePercent));

        // Processes
        Processes.Clear();
        foreach (var p in metrics.TopProcesses)
            Processes.Add(p);

        // Disks
        Disks.Clear();
        foreach (var d in metrics.Disks)
            Disks.Add(d);

        // Network
        NetworkAdapters.Clear();
        foreach (var n in metrics.NetworkAdapters)
            NetworkAdapters.Add(n);

        // Alert evaluation
        _alertService.Evaluate(metrics);

        // Persist every DbSaveIntervalSeconds (fire-and-forget with logged exceptions)
        _dbSaveCounter++;
        if (_dbSaveCounter >= DbSaveIntervalSeconds)
        {
            _dbSaveCounter = 0;
            var snapshot = metrics;
            _ = _dbService.SaveMetricAsync(snapshot).ContinueWith(
                t => Debug.WriteLine($"[MainViewModel] DB save failed: {t.Exception?.Message}"),
                System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
        }
    }

    private void OnAlertTriggered(object? sender, AlertInfo alert)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            Alerts.Insert(0, alert);
            LatestAlert = alert;
            HasAlert = true;
            AlertBorderColor = alert.Severity switch
            {
                AlertSeverity.Critical => "#ef4444",
                AlertSeverity.Warning => "#f59e0b",
                _ => "#3b82f6"
            };
        });
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string GetBarColor(double value, double crit, double warn)
        => value >= crit ? "#ef4444" : value >= warn ? "#f59e0b" : "#22c55e";

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1_073_741_824) return $"{bytes / 1_073_741_824.0:F1} GB";
        if (bytes >= 1_048_576) return $"{bytes / 1_048_576.0:F1} MB";
        return $"{bytes / 1_024.0:F1} KB";
    }

    public void Dispose()
    {
        _metricsService.MetricsUpdated -= OnMetricsUpdated;
        _alertService.AlertTriggered -= OnAlertTriggered;
    }
}
