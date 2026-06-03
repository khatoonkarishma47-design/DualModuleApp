using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DualModuleApp.Models;
using DualModuleApp.Services;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace DualModuleApp.ViewModels;

public partial class WeatherViewModel : ObservableObject
{
    private readonly WeatherService _weatherService;

    [ObservableProperty]
    private string _citySearchText = string.Empty;

    [ObservableProperty]
    private WeatherData? _currentWeather;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private string _loadingMessage = string.Empty;

    [ObservableProperty]
    private ObservableCollection<CityWeatherSummary> _searchedCities = [];

    // Bar Chart - Temperature comparison
    [ObservableProperty]
    private ObservableCollection<ISeries> _barSeries = [];

    [ObservableProperty]
    private ObservableCollection<Axis> _barXAxes = [new Axis { Labels = [] }];

    [ObservableProperty]
    private ObservableCollection<Axis> _barYAxes = [new Axis { Name = "Temperature (°C)", Labeler = v => $"{v:F0}°C" }];

    // Pie Chart - Humidity distribution
    [ObservableProperty]
    private ObservableCollection<ISeries> _pieSeries = [];

    // Heatmap-style - Wind speed over forecast
    [ObservableProperty]
    private ObservableCollection<ISeries> _heatSeries = [];

    [ObservableProperty]
    private ObservableCollection<Axis> _heatXAxes = [new Axis { Labels = [] }];

    [ObservableProperty]
    private ObservableCollection<Axis> _heatYAxes = [new Axis { Name = "Wind (m/s)", Labeler = v => $"{v:F1}" }];

    // Forecast data
    [ObservableProperty]
    private ObservableCollection<ForecastItem> _forecastItems = [];

    public WeatherViewModel(WeatherService weatherService)
    {
        _weatherService = weatherService;
    }

    partial void OnCitySearchTextChanged(string value)
    {
        if (HasError) HasError = false;
    }

    [RelayCommand]
    private async Task SearchCityAsync()
    {
        var city = CitySearchText?.Trim();
        if (string.IsNullOrWhiteSpace(city))
        {
            ErrorMessage = "Please enter a city name";
            HasError = true;
            return;
        }

        if (SearchedCities.Any(c => c.City.Equals(city, StringComparison.OrdinalIgnoreCase)))
        {
            ErrorMessage = "City already added";
            HasError = true;
            return;
        }

        IsLoading = true;
        LoadingMessage = $"Fetching weather for {city}...";
        HasError = false;

        try
        {
            var weather = await _weatherService.GetCurrentWeatherAsync(city);
            if (weather == null)
            {
                ErrorMessage = "No data received from API";
                HasError = true;
                return;
            }

            CurrentWeather = weather;

            var summary = new CityWeatherSummary
            {
                City = weather.City,
                Temperature = weather.Temperature,
                Humidity = weather.Humidity,
                WindSpeed = weather.WindSpeed,
                FetchedAt = weather.FetchedAt
            };
            SearchedCities.Add(summary);

            UpdateCharts();
            LoadingMessage = string.Empty;

            // Also fetch forecast
            try
            {
                var forecast = await _weatherService.GetForecastAsync(city);
                ForecastItems = new ObservableCollection<ForecastItem>(forecast.Take(8));
                UpdateHeatmapChart();
            }
            catch
            {
                // Forecast is optional, don't fail the whole operation
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            HasError = true;
        }
        finally
        {
            IsLoading = false;
            LoadingMessage = string.Empty;
        }
    }

    [RelayCommand]
    private void RemoveCity(CityWeatherSummary city)
    {
        SearchedCities.Remove(city);
        UpdateCharts();
    }

    [RelayCommand]
    private void ClearAll()
    {
        SearchedCities.Clear();
        CurrentWeather = null;
        BarSeries.Clear();
        PieSeries.Clear();
        HeatSeries.Clear();
        ForecastItems.Clear();
        ErrorMessage = string.Empty;
        HasError = false;
    }

    private void UpdateCharts()
    {
        // Bar Chart - Temperature per city
        var cities = SearchedCities.ToList();
        BarSeries = new ObservableCollection<ISeries>
        {
            new ColumnSeries<double>
            {
                Values = cities.Select(c => c.Temperature).ToList(),
                Name = "Temperature (°C)",
                Fill = new SolidColorPaint(SKColor.Parse("#4A6CF7")),
            }
        };
        BarXAxes = new ObservableCollection<Axis>
        {
            new() { Labels = cities.Select(c => c.City).ToList() }
        };
        BarYAxes = new ObservableCollection<Axis>
        {
            new() { Name = "Temperature (°C)", Labeler = v => $"{v:F0}°C" }
        };

        // Pie Chart - Humidity distribution
        PieSeries = new ObservableCollection<ISeries>(
            cities.Select((c, i) => new PieSeries<double>
            {
                Values = [c.Humidity],
                Name = $"{c.City} ({c.Humidity}%)",
                Fill = GetPieColor(i)
            })
        );
    }

    private void UpdateHeatmapChart()
    {
        if (ForecastItems.Count == 0) return;

        // Use a stacked area/line chart to simulate heatmap for wind speed over time
        HeatSeries = new ObservableCollection<ISeries>
        {
            new LineSeries<double>
            {
                Values = ForecastItems.Select(f => f.WindSpeed).ToList(),
                Name = "Wind Speed (m/s)",
                Fill = new SolidColorPaint(SKColor.Parse("#F39C12")) { IsAntialias = true },
                Stroke = new SolidColorPaint(SKColor.Parse("#E67E22")) { StrokeCap = SKStrokeCap.Round, StrokeThickness = 3 },
                GeometrySize = 8,
                GeometryFill = new SolidColorPaint(SKColor.Parse("#E74C3C")),
                GeometryStroke = new SolidColorPaint(SKColor.Parse("#C0392B")) { StrokeThickness = 2 }
            }
        };

        HeatXAxes = new ObservableCollection<Axis>
        {
            new() { Labels = ForecastItems.Select(f => f.DateTime.ToString("HH:mm")).ToList() }
        };
        HeatYAxes = new ObservableCollection<Axis>
        {
            new() { Name = "Wind (m/s)", Labeler = v => $"{v:F1}", MinLimit = 0 }
        };
    }

    private static SolidColorPaint GetPieColor(int index)
    {
        var colors = new[] { "#4A6CF7", "#27AE60", "#F39C12", "#E74C3C", "#9B59B6", "#1ABC9C", "#E67E22", "#3498DB" };
        return new SolidColorPaint(SKColor.Parse(colors[index % colors.Length]));
    }
}
