using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using ServerHealthAudit.Models;

namespace ServerHealthAudit.Services;

/// <summary>
/// Collects CPU, RAM, disk, network, and process metrics on Windows using
/// System.Diagnostics, DriveInfo, NetworkInterface, and PerformanceCounter.
/// </summary>
public sealed class MetricsService : IMetricsService
{
    private const int MaxHistorySize = 120; // 2 minutes at 1-second intervals

    private readonly ConcurrentQueue<SystemMetrics> _history = new();
    private readonly object _lock = new();
    private CancellationTokenSource? _cts;
    private Task? _pollingTask;

    // CPU performance counters
    private PerformanceCounter? _cpuCounter;

    // Network counters keyed by adapter name
    private readonly Dictionary<string, (PerformanceCounter Sent, PerformanceCounter Received)> _networkCounters = new();

    // Process CPU tracking
    private readonly Dictionary<int, (TimeSpan PrevCpu, DateTime PrevTime)> _processCpuTracking = new();

    public event EventHandler<SystemMetrics>? MetricsUpdated;
    public bool IsMonitoring { get; private set; }
    public SystemMetrics? Current { get; private set; }

    public IReadOnlyList<SystemMetrics> History
    {
        get
        {
            lock (_lock)
                return _history.ToList().AsReadOnly();
        }
    }

    public MetricsService()
    {
        // Only create PerformanceCounters on Windows
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            try
            {
                _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _cpuCounter.NextValue(); // first call always returns 0 – warm up
                InitializeNetworkCounters();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MetricsService] PerformanceCounter init failed: {ex.Message}");
            }
        }
    }

    private void InitializeNetworkCounters()
    {
        try
        {
            var category = new PerformanceCounterCategory("Network Interface");
            foreach (var instanceName in category.GetInstanceNames())
            {
                try
                {
                    var sent = new PerformanceCounter("Network Interface", "Bytes Sent/sec", instanceName);
                    var recv = new PerformanceCounter("Network Interface", "Bytes Received/sec", instanceName);
                    sent.NextValue();
                    recv.NextValue();
                    _networkCounters[instanceName] = (sent, recv);
                }
                catch { /* skip unavailable adapter */ }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MetricsService] Network counter init failed: {ex.Message}");
        }
    }

    public void StartMonitoring(int intervalMs = 1000)
    {
        if (IsMonitoring) return;

        _cts = new CancellationTokenSource();
        IsMonitoring = true;
        _pollingTask = Task.Run(() => PollLoopAsync(intervalMs, _cts.Token));
    }

    public void StopMonitoring()
    {
        if (!IsMonitoring) return;
        IsMonitoring = false;
        _cts?.Cancel();
    }

    private async Task PollLoopAsync(int intervalMs, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var start = DateTime.UtcNow;
            try
            {
                var metrics = CollectMetrics();
                EnqueueHistory(metrics);
                Current = metrics;
                MetricsUpdated?.Invoke(this, metrics);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MetricsService] Poll error: {ex.Message}");
            }

            var elapsed = (int)(DateTime.UtcNow - start).TotalMilliseconds;
            var delay = Math.Max(0, intervalMs - elapsed);
            if (delay > 0)
            {
                try { await Task.Delay(delay, token); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private SystemMetrics CollectMetrics()
    {
        var metrics = new SystemMetrics { Timestamp = DateTime.UtcNow };

        // ── CPU ──────────────────────────────────────────────────────────────
        metrics.CpuUsagePercent = GetCpuUsage();

        // ── RAM ──────────────────────────────────────────────────────────────
        GetRamInfo(out long totalRam, out long usedRam);
        metrics.TotalRamBytes = totalRam;
        metrics.UsedRamBytes = usedRam;
        metrics.RamUsagePercent = totalRam > 0 ? (usedRam / (double)totalRam) * 100.0 : 0;

        // ── Disks ────────────────────────────────────────────────────────────
        metrics.Disks = GetDiskInfo();

        // ── Network ──────────────────────────────────────────────────────────
        metrics.NetworkAdapters = GetNetworkInfo();

        // ── Processes ────────────────────────────────────────────────────────
        metrics.TopProcesses = GetTopProcesses();

        // ── Health Score ─────────────────────────────────────────────────────
        metrics.HealthScore = CalculateHealthScore(metrics);

        return metrics;
    }

    private double GetCpuUsage()
    {
        try
        {
            if (_cpuCounter != null)
                return Math.Round(_cpuCounter.NextValue(), 1);
        }
        catch { }

        // Fallback: rough estimate via process list delta
        return 0;
    }

    private static void GetRamInfo(out long total, out long used)
    {
        total = 0;
        used = 0;
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                var info = new MEMORYSTATUSEX();
                if (GlobalMemoryStatusEx(ref info))
                {
                    total = (long)info.ullTotalPhys;
                    used = (long)(info.ullTotalPhys - info.ullAvailPhys);
                }
            }
            else
            {
                // Linux fallback
                total = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
                used = total - GC.GetGCMemoryInfo().MemoryLoadBytes;
            }
        }
        catch { }
    }

    private static List<DiskInfo> GetDiskInfo()
    {
        var result = new List<DiskInfo>();
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady) continue;
                result.Add(new DiskInfo
                {
                    Name = drive.Name,
                    VolumeLabel = drive.VolumeLabel,
                    DriveType = drive.DriveType.ToString(),
                    TotalBytes = drive.TotalSize,
                    FreeBytes = drive.AvailableFreeSpace
                });
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MetricsService] Disk error: {ex.Message}");
        }
        return result;
    }

    private List<NetworkInfo> GetNetworkInfo()
    {
        var result = new List<NetworkInfo>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                var stats = nic.GetIPv4Statistics();
                long sentRate = 0, recvRate = 0;

                // Map from .NET NIC name to PerformanceCounter instance name
                var counterKey = _networkCounters.Keys
                    .FirstOrDefault(k => k.Contains(nic.Name, StringComparison.OrdinalIgnoreCase)
                                       || nic.Description.Contains(k, StringComparison.OrdinalIgnoreCase));

                if (counterKey != null)
                {
                    try
                    {
                        sentRate = (long)_networkCounters[counterKey].Sent.NextValue();
                        recvRate = (long)_networkCounters[counterKey].Received.NextValue();
                    }
                    catch { }
                }

                result.Add(new NetworkInfo
                {
                    Name = nic.Name,
                    Description = nic.Description,
                    BytesSentPerSecond = sentRate,
                    BytesReceivedPerSecond = recvRate,
                    TotalBytesSent = stats.BytesSent,
                    TotalBytesReceived = stats.BytesReceived,
                    IsActive = true
                });
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MetricsService] Network error: {ex.Message}");
        }
        return result;
    }

    private List<ProcessInfo> GetTopProcesses(int topN = 20)
    {
        var processes = new List<ProcessInfo>();
        try
        {
            var now = DateTime.UtcNow;
            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    double cpuPct = 0;
                    if (_processCpuTracking.TryGetValue(proc.Id, out var prev))
                    {
                        var elapsed = (now - prev.PrevTime).TotalSeconds;
                        if (elapsed > 0)
                        {
                            var cpuDelta = (proc.TotalProcessorTime - prev.PrevCpu).TotalSeconds;
                            cpuPct = Math.Round(cpuDelta / (elapsed * Environment.ProcessorCount) * 100.0, 1);
                            cpuPct = Math.Max(0, Math.Min(100, cpuPct));
                        }
                    }
                    _processCpuTracking[proc.Id] = (proc.TotalProcessorTime, now);

                    processes.Add(new ProcessInfo
                    {
                        Id = proc.Id,
                        Name = proc.ProcessName,
                        CpuUsagePercent = cpuPct,
                        WorkingSetBytes = proc.WorkingSet64
                    });
                }
                catch { /* access denied or exited */ }
            }

            // Clean up stale tracking entries
            var liveIds = processes.Select(p => p.Id).ToHashSet();
            foreach (var id in _processCpuTracking.Keys.Except(liveIds).ToList())
                _processCpuTracking.Remove(id);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MetricsService] Process error: {ex.Message}");
        }

        return processes
            .OrderByDescending(p => p.CpuUsagePercent)
            .ThenByDescending(p => p.WorkingSetBytes)
            .Take(topN)
            .ToList();
    }

    private static int CalculateHealthScore(SystemMetrics m)
    {
        // Deduct points for high utilisation
        double score = 100;
        score -= Math.Max(0, m.CpuUsagePercent - 50) * 0.6;
        score -= Math.Max(0, m.RamUsagePercent - 60) * 0.5;

        if (m.Disks.Any())
        {
            var maxDiskUsage = m.Disks.Max(d => d.UsagePercent);
            score -= Math.Max(0, maxDiskUsage - 70) * 0.3;
        }

        return (int)Math.Clamp(Math.Round(score), 0, 100);
    }

    private void EnqueueHistory(SystemMetrics metrics)
    {
        _history.Enqueue(metrics);
        while (_history.Count > MaxHistorySize)
            _history.TryDequeue(out _);
    }

    // ── Win32 interop ─────────────────────────────────────────────────────────

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;

        public MEMORYSTATUSEX() { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)); }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    public void Dispose()
    {
        StopMonitoring();
        _cpuCounter?.Dispose();
        foreach (var (sent, recv) in _networkCounters.Values)
        {
            sent.Dispose();
            recv.Dispose();
        }
        _networkCounters.Clear();
    }
}
