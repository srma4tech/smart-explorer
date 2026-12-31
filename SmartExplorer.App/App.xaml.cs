using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using SmartExplorer.App.ViewModels;
using SmartExplorer.Core.Services;
using SmartExplorer.Data.Repositories;
using SmartExplorer.Data.Services;
using SmartExplorer.Shell.Services;

namespace SmartExplorer.App;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();
        services.AddSingleton<IShellService, WindowsShellService>();
        services.AddSingleton<IDriveScanner, DriveScanner>();
        services.AddSingleton<IFileIndexRepository, SqliteFileIndexRepository>();
        services.AddSingleton<DriveWatcherService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        _serviceProvider = services.BuildServiceProvider();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}