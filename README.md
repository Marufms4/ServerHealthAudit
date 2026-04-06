# ServerHealthAudit

> **Real-time server performance monitoring dashboard** built with C# / .NET 8 / WPF

---

## 🖥 Overview

**ServerHealthAudit** is a production-ready Windows desktop application that monitors and visualises:

| Metric | Details |
|---|---|
| CPU Usage | Live % via `PerformanceCounter` |
| RAM Usage | Used / Total via Win32 `GlobalMemoryStatusEx` |
| Disk Usage | Per drive – used, free, total, % |
| Network | Per adapter – send/receive rates |
| Processes | Top 20 by CPU & memory |

### Key Features

- **Dark-theme WPF dashboard** with tabbed layout (Overview, Charts, Processes, Network, Alerts)
- **Real-time charts** (LiveCharts2) updating every second with 60-second rolling window
- **Health Score** (0–100) computed from CPU, RAM, and disk utilisation
- **Alert system** – configurable thresholds for CPU (>80%), RAM (>85%), Disk (>90%)
- **SQLite logging** – metrics stored every 5 seconds, queryable for historical trends
- **Report export** – HTML and PDF reports (QuestPDF) with summary stats, process table, disk info
- **Clean Architecture** – MVVM pattern, DI container, separated Models / Services / ViewModels / Views

---

## 🧱 Tech Stack

| Layer | Technology |
|---|---|
| Language | C# 12 |
| Framework | .NET 8 (LTS) |
| UI | WPF + MVVM (CommunityToolkit.Mvvm) |
| Charts | LiveChartsCore.SkiaSharpView.WPF |
| Database | SQLite via Microsoft.Data.Sqlite |
| PDF Reports | QuestPDF |
| Metrics | System.Diagnostics, PerformanceCounter, Win32 interop |

---

## 📁 Project Structure

```
ServerHealthAudit/
├── ServerHealthAudit.sln
└── src/
    └── ServerHealthAudit/
        ├── ServerHealthAudit.csproj
        ├── App.xaml / App.xaml.cs          ← DI container setup
        ├── Models/
        │   ├── SystemMetrics.cs
        │   ├── ProcessInfo.cs
        │   ├── DiskInfo.cs
        │   ├── NetworkInfo.cs
        │   ├── AlertInfo.cs
        │   └── MetricRecord.cs
        ├── Services/
        │   ├── IMetricsService.cs / MetricsService.cs
        │   ├── IDatabaseService.cs / DatabaseService.cs
        │   ├── IAlertService.cs / AlertService.cs
        │   └── IReportService.cs / ReportService.cs
        ├── ViewModels/
        │   ├── BaseViewModel.cs
        │   └── MainViewModel.cs
        ├── Views/
        │   ├── MainWindow.xaml / MainWindow.xaml.cs
        │   └── (additional views per tab)
        ├── Helpers/
        │   └── ValueConverters.cs
        └── Resources/
            └── Styles.xaml                 ← dark theme styles
```

---

## ⚙️ Requirements

- **Windows 10 / 11** (WPF is Windows-only)
- **.NET 8 SDK** – [download](https://dotnet.microsoft.com/download/dotnet/8.0)
- **Visual Studio 2022** (v17.8+) or **JetBrains Rider**
- Administrator rights recommended (for full `PerformanceCounter` access)

---

## 🚀 Quick Start

### Clone & Build

```bash
git clone https://github.com/Marufms4/ServerHealthAudit.git
cd ServerHealthAudit
dotnet restore src/ServerHealthAudit/ServerHealthAudit.csproj
dotnet build   src/ServerHealthAudit/ServerHealthAudit.csproj -c Release
```

### Run

```bash
dotnet run --project src/ServerHealthAudit/ServerHealthAudit.csproj
```

Or open `ServerHealthAudit.sln` in Visual Studio and press **F5**.

### Publish (self-contained)

```bash
dotnet publish src/ServerHealthAudit/ServerHealthAudit.csproj \
  -c Release \
  -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -o ./publish
```

---

## 📦 NuGet Packages

| Package | Version | Purpose |
|---|---|---|
| `CommunityToolkit.Mvvm` | 8.2.2 | `ObservableProperty`, `RelayCommand` |
| `LiveChartsCore.SkiaSharpView.WPF` | 2.0.0-rc3 | Real-time line charts |
| `Microsoft.Data.Sqlite` | 8.0.4 | SQLite storage |
| `QuestPDF` | 2024.3.5 | PDF report generation |
| `System.Management` | 8.0.0 | WMI helpers |

---

## 🔔 Alert Thresholds (configurable in UI)

| Metric | Default threshold |
|---|---|
| CPU | > 80% |
| RAM | > 85% |
| Disk | > 90% |

Thresholds are adjustable via sliders on the **Alerts** tab. Alerts include a 30-second cool-down per metric to prevent notification spam.

---

## 📄 Report Generation

Click **📄 HTML** or **📑 PDF** in the toolbar to export a report.  
Reports include:
- Summary statistics (avg/max CPU, RAM, Health Score)
- Current snapshot (disk, process tables)
- Historical records (last 200 entries from SQLite)

---

## 🗄 Database

Metrics are persisted every **5 seconds** to:

```
%LOCALAPPDATA%\ServerHealthAudit\metrics.db
```

SQLite schema:
```sql
CREATE TABLE MetricRecords (
    Id            INTEGER PRIMARY KEY AUTOINCREMENT,
    Timestamp     TEXT    NOT NULL,
    CpuUsage      REAL    NOT NULL,
    RamUsage      REAL    NOT NULL,
    UsedRamBytes  INTEGER NOT NULL,
    TotalRamBytes INTEGER NOT NULL,
    HealthScore   INTEGER NOT NULL
);
```

---

## 🔧 Troubleshooting

### Build fails with "path exceeds the OS max path limit" (Windows MAX_PATH)

**Symptom:**

```
The expression "[MSBuild]::NormalizePath(...ServerHealthAudit_nayja23c_wpftmp.genruntimeconfig.cache)"
cannot be evaluated. Path … exceeds the OS max path limit. The fully qualified file name must be less
than 260 characters.
```

**Why it happens:** Windows limits file paths to 260 characters by default. WPF builds generate
temporary intermediate files with long auto-generated names (e.g. `ServerHealthAudit_nayja23c_wpftmp.*`).
If the repository is cloned into a deeply nested folder (such as a ZIP extracted to
`Downloads\ServerHealthAudit-copilot-create-performance-monitoring-dashboard\ServerHealthAudit-copilot-create-performance-monitoring-dashboard\`)
the combined path length exceeds 260 characters.

**Fix A — Automatic (already applied in this repo):**

`Directory.Build.props` at the repository root redirects all `obj/` and `bin/` build artefacts to:

```
%USERPROFILE%\.sha-build\obj\ServerHealthAudit\
%USERPROFILE%\.sha-build\bin\ServerHealthAudit\
```

This short, fixed path is independent of where the repository lives on disk. The redirect is
automatically active on Windows (skipped on CI and non-Windows). **No manual action required** —
just build normally.

**Fix B — Enable Windows Long Paths system-wide:**

If you prefer build outputs to stay next to the source, enable Long Path support in Windows:

1. Open **PowerShell as Administrator** and run:
   ```powershell
   Set-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem' `
                    -Name LongPathsEnabled -Value 1
   ```
2. Restart your machine (or sign out and back in).
3. Ensure `.NET SDK 6+` is installed — it is already Long Path–aware.

**Fix C — Clone to a shorter path:**

Clone the repository into a directory with a short path, e.g.:

```powershell
git clone https://github.com/Marufms4/ServerHealthAudit.git C:\Dev\SHA
```

---

## 🎨 UI Screenshots

> Launch the app – it auto-starts monitoring on first open.  
> Use the **Start / Stop** button to pause/resume collection.

---

## 📝 License

MIT License — free for personal and commercial use.
