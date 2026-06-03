using System.Net.Http;
using System.Net.Http.Json;
using DualModuleApp.Models;

namespace DualModuleApp.Services;

public class WeatherService
{
    private readonly HttpClient _httpClient;
    private const string ApiKey = "51f2d8f957ffcabdd2ef1e89a1cdab4d"; // Replace with your OpenWeatherMap API key
    private const string BaseUrl = "https://api.openweathermap.org/data/2.5";

    public WeatherService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<WeatherData?> GetCurrentWeatherAsync(string city)
    {
        try
        {
            var url = $"{BaseUrl}/weather?q={Uri.EscapeDataString(city)}&appid={ApiKey}&units=metric";
            var response = await _httpClient.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new HttpRequestException($"API error: {response.StatusCode} - {errorContent}");
            }

            var json = await response.Content.ReadFromJsonAsync<OpenWeatherResponse>();
            if (json == null) return null;

            return new WeatherData
            {
                City = json.Name ?? city,
                Temperature = json.Main?.Temp ?? 0,
                FeelsLike = json.Main?.FeelsLike ?? 0,
                TempMin = json.Main?.TempMin ?? 0,
                TempMax = json.Main?.TempMax ?? 0,
                Humidity = json.Main?.Humidity ?? 0,
                WindSpeed = json.Wind?.Speed ?? 0,
                WindDeg = json.Wind?.Deg ?? 0,
                Pressure = json.Main?.Pressure ?? 0,
                Visibility = json.Visibility,
                Description = json.Weather?.FirstOrDefault()?.Description ?? "N/A",
                Icon = json.Weather?.FirstOrDefault()?.Icon ?? "",
                FetchedAt = DateTime.Now
            };
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to fetch weather for '{city}': {ex.Message}", ex);
        }
    }

    public async Task<List<ForecastItem>> GetForecastAsync(string city)
    {
        try
        {
            var url = $"{BaseUrl}/forecast?q={Uri.EscapeDataString(city)}&appid={ApiKey}&units=metric";
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadFromJsonAsync<OpenWeatherForecastResponse>();
            if (json?.List == null) return [];

            return json.List.Select(item => new ForecastItem
            {
                DateTime = DateTimeOffset.FromUnixTimeSeconds(item.Dt).DateTime,
                Temperature = item.Main?.Temp ?? 0,
                Humidity = item.Main?.Humidity ?? 0,
                WindSpeed = item.Wind?.Speed ?? 0,
                Description = item.Weather?.FirstOrDefault()?.Description ?? ""
            }).ToList();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to fetch forecast for '{city}': {ex.Message}", ex);
        }
    }

    // JSON response models for deserialization
    private class OpenWeatherResponse
    {
        public string? Name { get; set; }
        public MainInfo? Main { get; set; }
        public List<WeatherInfo>? Weather { get; set; }
        public WindInfo? Wind { get; set; }
        public int Visibility { get; set; } = 0;
    }

    private class OpenWeatherForecastResponse
    {
        public List<ForecastListItem>? List { get; set; }
    }

    private class ForecastListItem
    {
        public long Dt { get; set; }
        public MainInfo? Main { get; set; }
        public List<WeatherInfo>? Weather { get; set; }
        public WindInfo? Wind { get; set; }
    }

    private class MainInfo
    {
        public double Temp { get; set; }
        public double FeelsLike { get; set; }
        public double TempMin { get; set; }
        public double TempMax { get; set; }
        public int Humidity { get; set; }
        public double Pressure { get; set; }
    }

    private class WeatherInfo
    {
        public string? Description { get; set; }
        public string? Icon { get; set; }
    }

    private class WindInfo
    {
        public double Speed { get; set; }
        public int Deg { get; set; }
    }
}
