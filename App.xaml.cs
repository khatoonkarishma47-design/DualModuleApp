using DualModuleApp.Services;
using DualModuleApp.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DualModuleApp;

public partial class App : System.Windows.Application
{
    private ServiceProvider _serviceProvider = null!;

    private void OnStartup(object sender, System.Windows.StartupEventArgs e)
    {
        var services = new ServiceCollection();

        // Services
        services.AddSingleton<CompressionService>();
        services.AddHttpClient<WeatherService>();

        // ViewModels
        services.AddTransient<CompressionViewModel>();
        services.AddTransient<WeatherViewModel>();
        services.AddSingleton<MainViewModel>();

        _serviceProvider = services.BuildServiceProvider();

        var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
        var mainWindow = new MainWindow { DataContext = mainVm };
        mainWindow.Show();
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}

