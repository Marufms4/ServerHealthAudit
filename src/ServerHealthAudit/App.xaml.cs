using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ServerHealthAudit.Services;
using ServerHealthAudit.ViewModels;
using ServerHealthAudit.Views;

namespace ServerHealthAudit;

/// <summary>
/// Application entry point. Sets up the DI container and launches the main window.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // Services
        services.AddSingleton<IMetricsService, MetricsService>();
        services.AddSingleton<IDatabaseService, DatabaseService>();
        services.AddSingleton<IAlertService, AlertService>();
        services.AddSingleton<IReportService, ReportService>();

        // ViewModels
        services.AddSingleton<MainViewModel>();

        // Views
        services.AddTransient<MainWindow>();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.GetService<IMetricsService>()?.Dispose();
        _serviceProvider?.GetService<IDatabaseService>()?.Dispose();
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}
