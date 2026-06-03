using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace DualModuleApp.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    private ObservableObject _currentView = null!;

    [ObservableProperty]
    private string _selectedModule = "Compression";

    public CompressionViewModel CompressionVm { get; }
    public WeatherViewModel WeatherVm { get; }

    public MainViewModel(CompressionViewModel compressionVm, WeatherViewModel weatherVm)
    {
        CompressionVm = compressionVm;
        WeatherVm = weatherVm;
        CurrentView = CompressionVm;
    }

    [RelayCommand]
    private void SwitchToCompression()
    {
        SelectedModule = "Compression";
        CurrentView = CompressionVm;
    }

    [RelayCommand]
    private void SwitchToWeather()
    {
        SelectedModule = "Weather";
        CurrentView = WeatherVm;
    }
}
