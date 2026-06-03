# DualModuleApp — Detailed Documentation

## Overview

**DualModuleApp** is a WPF (.NET 10) desktop application that combines two independent functional modules into a single window with a sidebar navigation system:

1. **Compression Module** — Compress folders into ZIP archives or extract existing ZIP files, with progress reporting and cancellation support.
2. **Weather Module** — Search city weather data via the OpenWeatherMap API, view current conditions, and compare multiple cities through interactive charts (bar, pie, line/heatmap).

The app follows the **MVVM** pattern using `CommunityToolkit.Mvvm`, uses **Microsoft.Extensions.DependencyInjection** for service composition, and **LiveCharts2 (SkiaSharp)** for data visualization.

---

## Project Structure

```
DualModuleApp/
├── App.xaml / App.xaml.cs          — Application entry point & DI container
├── AssemblyInfo.cs                 — WPF theme info attribute
├── DualModuleApp.csproj           — Project file (.NET 10, WPF + WinForms)
├── MainWindow.xaml / .cs          — Shell window with sidebar navigation
│
├── Converters/
│   └── Converters.cs              — 5 WPF IValueConverter implementations
│
├── Models/
│   ├── CompressionTask.cs         — Compression/extraction task model + enum
│   └── WeatherData.cs             — Weather, CityWeatherSummary, ForecastItem
│
├── Services/
│   ├── CompressionService.cs      — ZIP compress/extract logic with progress
│   └── WeatherService.cs          — OpenWeatherMap API client
│
├── ViewModels/
│   ├── MainViewModel.cs           — Navigation controller between modules
│   ├── CompressionViewModel.cs    — Compression module state & commands
│   └── WeatherViewModel.cs        — Weather module state, commands & charts
│
└── Views/
    ├── CompressionView.xaml / .cs  — Compression module UI
    └── WeatherView.xaml / .cs      — Weather module UI
```

---

## Technology Stack

| Component | Technology / Package | Version |
|---|---|---|
| Framework | .NET (Windows Desktop) | 10.0 |
| UI Framework | WPF | — |
| Dialog Support | Windows Forms (FolderBrowserDialog) | — |
| MVVM Toolkit | CommunityToolkit.Mvvm | 8.4.2 |
| Charts | LiveChartsCore.SkiaSharpView.WPF | 2.0.0-rc5.2 |
| DI Container | Microsoft.Extensions.DependencyInjection | 9.0.4 |
| HTTP Client | Microsoft.Extensions.Http | 9.0.4 |
| Nullable Reference Types | Enabled | — |
| Implicit Usings | Enabled | — |

---

## Architecture

### MVVM Pattern

The application strictly follows the MVVM (Model-View-ViewModel) pattern:

- **Models** — Pure data classes with no business logic (`CompressionTask`, `WeatherData`, `ForecastItem`, `CityWeatherSummary`).
- **ViewModels** — Inherit from `ObservableObject` (CommunityToolkit). Use `[ObservableProperty]` for bindable properties and `[RelayCommand]` for ICommand generation. Contain all business and UI logic.
- **Views** — XAML `UserControl` instances with no code-behind logic (only `InitializeComponent`). Data-bound to ViewModels via WPF's `DataContext` mechanism.
- **Services** — Encapsulate external I/O (file system, HTTP API). Injected into ViewModels via DI.

### Dependency Injection

Configured in `App.xaml.cs` → `OnStartup`:

```csharp
var services = new ServiceCollection();

// Services
services.AddSingleton<CompressionService>();
services.AddHttpClient<WeatherService>();

// ViewModels
services.AddTransient<CompressionViewModel>();
services.AddTransient<WeatherViewModel>();
services.AddSingleton<MainViewModel>();
```

- **CompressionService** — Singleton (stateless, no external resources to track).
- **WeatherService** — Registered via `AddHttpClient` which manages `HttpClient` lifecycle, pooling, and disposal.
- **CompressionViewModel / WeatherViewModel** — Transient (fresh instance per resolve).
- **MainViewModel** — Singleton (owns the navigation state for the entire app lifetime).

The `ServiceProvider` is disposed on application exit (`App.OnExit`).

### View Navigation

Navigation is implemented via **DataTemplate-based implicit view resolution**:

1. `MainViewModel.CurrentView` holds a reference to either `CompressionViewModel` or `WeatherViewModel`.
2. `MainWindow.xaml` defines `DataTemplate` mappings:
   ```xml
   <DataTemplate DataType="{x:Type vm:CompressionViewModel}">
       <v:CompressionView/>
   </DataTemplate>
   <DataTemplate DataType="{x:Type vm:WeatherViewModel}">
       <v:WeatherView/>
   </DataTemplate>
   ```
3. A `ContentControl` bound to `CurrentView` automatically instantiates the correct `UserControl` based on the ViewModel's runtime type.
4. Sidebar `RadioButton` commands (`SwitchToCompressionCommand`, `SwitchToWeatherCommand`) swap `CurrentView`.

---

## Module 1: Compression

### Purpose

Allows users to compress a folder into a `.zip` archive or extract an existing `.zip` archive to a destination folder, with real-time progress reporting and cancellation.

### Model — `CompressionTask`

| Property | Type | Description |
|---|---|---|
| `SourcePath` | `string` | Source folder (compress) or ZIP file (extract) path |
| `DestinationPath` | `string` | Destination ZIP (compress) or folder (extract) path |
| `Mode` | `CompressionMode` | `Compress` or `Extract` |
| `ProgressPercent` | `double` | 0–100 progress percentage |
| `StatusMessage` | `string` | Human-readable status text |
| `IsComplete` | `bool` | Whether the operation finished |
| `HasError` | `bool` | Whether an error occurred |
| `ErrorMessage` | `string` | Error description if `HasError` is true |
| `OriginalSizeBytes` | `long` | Size of source in bytes |
| `CompressedSizeBytes` | `long` | Size of output in bytes |
| `ElapsedTime` | `TimeSpan` | Wall-clock duration of the operation |

**Enum `CompressionMode`**: `Compress`, `Extract`

### Service — `CompressionService`

A stateless service with three public members:

| Member | Signature | Description |
|---|---|---|
| `CompressFolderAsync` | `(string sourceFolder, string destinationZip, IProgress<double> progress, CancellationToken ct) → Task<CompressionTask>` | Enumerates all files in `sourceFolder`, creates a ZIP archive at `destinationZip` with `CompressionLevel.Optimal`, reports per-file progress. On cancellation, deletes the partial ZIP. |
| `ExtractZipAsync` | `(string sourceZip, string destinationFolder, IProgress<double> progress, CancellationToken ct) → Task<CompressionTask>` | Opens `sourceZip`, extracts all entries to `destinationFolder`, reports per-entry progress. |
| `FormatSize` | `(long bytes) → string` | Converts byte count to human-readable string (e.g., `"1.5 MB"`). Uses B/KB/MB/GB suffixes. |

**Error handling**: Both async methods catch `OperationCanceledException` (sets `HasError`, deletes partial output for compress) and generic `Exception` (sets `HasError` + `ErrorMessage`). They never throw — they always return a `CompressionTask` with the result status.

### ViewModel — `CompressionViewModel`

**Bindable Properties** (`[ObservableProperty]`):

| Property | Type | Default | Description |
|---|---|---|---|
| `SourcePath` | `string` | `""` | Selected source path |
| `DestinationPath` | `string` | `""` | Selected destination path |
| `ProgressPercent` | `double` | `0` | Current progress 0–100 |
| `StatusMessage` | `string` | `"Ready"` | Status text shown during operation |
| `IsBusy` | `bool` | `false` | True while compress/extract is running |
| `IsCompressMode` | `bool` | `true` | `true` = Compress, `false` = Extract |
| `ValidationError` | `string` | `""` | Validation error message |
| `ResultSummary` | `string` | `""` | Formatted result string after completion |
| `HasResult` | `bool` | `false` | True when a successful result is available |
| `CanCancel` | `bool` | `false` | True while operation is cancellable |

**Collections**:
- `RecentTasks` (`ObservableCollection<CompressionTask>`) — Last 10 completed tasks (most recent first).

**Commands** (`[RelayCommand]`):

| Command | Method | Description |
|---|---|---|
| `BrowseSourceCommand` | `BrowseSource()` | Opens `FolderBrowserDialog` (compress mode) or `OpenFileDialog` for .zip (extract mode) |
| `BrowseDestinationCommand` | `BrowseDestination()` | Opens `SaveFileDialog` for .zip (compress mode) or `FolderBrowserDialog` (extract mode) |
| `ExecuteCommand` | `ExecuteAsync()` | Validates inputs, then calls `CompressFolderAsync` or `ExtractZipAsync` with progress/cancellation |
| `CancelCommand` | `Cancel()` | Cancels the running operation via `CancellationTokenSource` |

**Validation** (`Validate()` method):
- Source path must not be empty.
- Source must exist (folder for compress, file for extract).
- Destination path must not be empty.
- Destination must end in `.zip` for compress mode.

**Side effect on mode change**: `OnIsCompressModeChanged` clears result and validation state when toggling between Compress/Extract.

### View — `CompressionView.xaml`

A scrollable `UserControl` with card-based layout:

| UI Section | Description |
|---|---|
| **Header** | Title "File Compression Tool" + subtitle |
| **Mode Toggle** | Two radio buttons bound to `IsCompressMode` |
| **Source Card** | Read-only TextBox + Browse button → `BrowseSourceCommand` |
| **Destination Card** | Read-only TextBox + Browse button → `BrowseDestinationCommand` |
| **Validation Error** | Red TextBlock, visible when `ValidationError` is non-empty |
| **Action Buttons** | "Start" (PrimaryBtn) → `ExecuteCommand`, "Cancel" (DangerBtn) → `CancelCommand`, visible only when `CanCancel` is true |
| **Progress Card** | Visible when `IsBusy`; shows `StatusMessage`, `ProgressBar`, and percentage label |
| **Result Card** | Visible when `HasResult`; green background, shows `ResultSummary` |

**Shared Styles** defined locally: `Card` (white rounded border with drop shadow), `PrimaryBtn` (blue), `DangerBtn` (red), `InputBox`, `FieldLabel`.

---

## Module 2: Weather

### Purpose

Search city weather using the OpenWeatherMap API, display current conditions, compare multiple cities via interactive charts, and view wind speed forecasts.

### Models

#### `WeatherData`

| Property | Type | Description |
|---|---|---|
| `City` | `string` | City name from API |
| `Temperature` | `double` | Current temperature (°C, metric) |
| `FeelsLike` | `double` | "Feels like" temperature (°C) |
| `TempMin` | `double` | Min temperature |
| `TempMax` | `double` | Max temperature |
| `Humidity` | `int` | Humidity percentage |
| `WindSpeed` | `double` | Wind speed (m/s) |
| `WindDeg` | `int` | Wind direction (degrees) |
| `Pressure` | `double` | Atmospheric pressure (hPa) |
| `Visibility` | `int` | Visibility (meters) |
| `Description` | `string` | Weather condition description |
| `Icon` | `string` | OpenWeatherMap icon code |
| `FetchedAt` | `DateTime` | Timestamp of data fetch |

#### `CityWeatherSummary`

Lightweight summary used for the searched-cities list and chart data:

| Property | Type | Description |
|---|---|---|
| `City` | `string` | City name |
| `Temperature` | `double` | Temperature (°C) |
| `Humidity` | `int` | Humidity % |
| `WindSpeed` | `double` | Wind speed (m/s) |
| `FetchedAt` | `DateTime` | Fetch timestamp |

#### `ForecastItem`

| Property | Type | Description |
|---|---|---|
| `DateTime` | `DateTime` | Forecast time |
| `Temperature` | `double` | Temperature (°C) |
| `Humidity` | `int` | Humidity % |
| `WindSpeed` | `double` | Wind speed (m/s) |
| `Description` | `string` | Condition description |

### Service — `WeatherService`

An HTTP client service for the OpenWeatherMap API.

**Configuration**:
- API Key: Hardcoded constant (placeholder: `51f2d8f957ffcabdd2ef1e89a1cdab4d`)
- Base URL: `https://api.openweathermap.org/data/2.5`
- Units: Metric (`units=metric`)

| Method | Signature | Description |
|---|---|---|
| `GetCurrentWeatherAsync` | `(string city) → Task<WeatherData?>` | Calls `/weather` endpoint. Returns null if deserialization fails. Throws `InvalidOperationException` on HTTP or deserialization errors. |
| `GetForecastAsync` | `(string city) → Task<List<ForecastItem>>` | Calls `/forecast` endpoint. Returns 5-day/3-hour forecast items. Returns empty list if no data. Throws `InvalidOperationException` on errors. |

**Internal JSON models** (private classes for `System.Text.Json` deserialization):
- `OpenWeatherResponse` — Top-level current weather response
- `OpenWeatherForecastResponse` — Top-level forecast response
- `ForecastListItem` — Individual forecast entry
- `MainInfo` — Temperature, humidity, pressure fields
- `WeatherInfo` — Description, icon fields
- `WindInfo` — Speed, direction fields

### ViewModel — `WeatherViewModel`

**Bindable Properties** (`[ObservableProperty]`):

| Property | Type | Default | Description |
|---|---|---|---|
| `CitySearchText` | `string` | `""` | Search input text |
| `CurrentWeather` | `WeatherData?` | `null` | Most recently fetched weather data |
| `IsLoading` | `bool` | `false` | True while API call is in progress |
| `ErrorMessage` | `string` | `""` | Error text to display |
| `HasError` | `bool` | `false` | Whether an error is active |
| `LoadingMessage` | `string` | `""` | Loading status text |
| `SearchedCities` | `ObservableCollection<CityWeatherSummary>` | `[]` | All searched cities |
| `BarSeries` | `ObservableCollection<ISeries>` | `[]` | Bar chart series (temperature) |
| `BarXAxes` | `ObservableCollection<Axis>` | `[empty labels]` | Bar chart X-axis config |
| `BarYAxes` | `ObservableCollection<Axis>` | `[Temperature °C]` | Bar chart Y-axis config |
| `PieSeries` | `ObservableCollection<ISeries>` | `[]` | Pie chart series (humidity) |
| `HeatSeries` | `ObservableCollection<ISeries>` | `[]` | Line chart series (wind speed forecast) |
| `HeatXAxes` | `ObservableCollection<Axis>` | `[empty labels]` | Heatmap X-axis (time labels) |
| `HeatYAxes` | `ObservableCollection<Axis>` | `[Wind m/s]` | Heatmap Y-axis config |
| `ForecastItems` | `ObservableCollection<ForecastItem>` | `[]` | Forecast data (first 8 entries) |

**Commands** (`[RelayCommand]`):

| Command | Method | Description |
|---|---|---|
| `SearchCityCommand` | `SearchCityAsync()` | Validates input, checks for duplicates, fetches current weather + forecast, updates charts |
| `RemoveCityCommand` | `RemoveCity(CityWeatherSummary)` | Removes a city from the list and refreshes charts |
| `ClearAllCommand` | `ClearAll()` | Clears all cities, weather data, charts, and errors |

**Chart Update Logic**:

| Chart | Method | Series Type | Data | Colors |
|---|---|---|---|---|
| **Bar (Temperature)** | `UpdateCharts()` | `ColumnSeries<double>` | Temperature per city | Solid `#4A6CF7` (blue) |
| **Pie (Humidity)** | `UpdateCharts()` | `PieSeries<double>` | Humidity per city | Rotating palette: `#4A6CF7`, `#27AE60`, `#F39C12`, `#E74C3C`, `#9B59B6`, `#1ABC9C`, `#E67E22`, `#3498DB` |
| **Line (Wind Forecast)** | `UpdateHeatmapChart()` | `LineSeries<double>` | Wind speed over forecast time | Fill `#F39C12`, Stroke `#E67E22`, Geometry `#E74C3C`/`#C0392B` |

**Side effect on search text change**: `OnCitySearchTextChanged` clears error state when user starts typing.

**Forecast handling**: Forecast fetch is wrapped in a try/catch that silently ignores failures — the current weather display succeeds even if the forecast API fails.

### View — `WeatherView.xaml`

A scrollable `UserControl` with card-based layout:

| UI Section | Description |
|---|---|
| **Header** | Title "Weather Dashboard" + subtitle |
| **Search Card** | TextBox (with Enter key binding) + Search button + Clear button + error display |
| **Loading Card** | Indeterminate ProgressBar + loading message, visible when `IsLoading` |
| **Current Weather Card** | 4-column grid: City/Description, Temperature/FeelsLike, Humidity, Wind. Visible when `CurrentWeather` is not null. |
| **Charts Row** | Two side-by-side cards: Bar chart (temperature comparison) and Pie chart (humidity distribution). Uses `lvc:CartesianChart` and `lvc:PieChart`. |
| **Wind Forecast Chart** | Full-width card with `lvc:CartesianChart` line chart for wind speed over forecast period. |
| **Searched Cities List** | `ItemsControl` with per-city rows showing City, Temperature, Humidity, WindSpeed, and a remove (✕) button. |

---

## Converters

All converters are in `DualModuleApp.Converters` namespace, defined in `Converters.cs`:

| Converter | Conversion Logic | Parameter Support |
|---|---|---|
| `BoolToVisibilityConverter` | `true` → `Visible`, `false` → `Collapsed` | `"Invert"` parameter reverses the logic |
| `NullToVisibilityConverter` | `null` → `Collapsed`, non-null → `Visible` | `"Invert"` parameter reverses the logic |
| `DoubleToPercentConverter` | `double` → `"{value:F0}%"` string | None |
| `StringToVisibilityConverter` | Empty/null → `Collapsed`, non-empty → `Visible`. Has static `Instance` property. | None |
| `InvertBoolConverter` | `true` → `false`, `false` → `true`. Has static `Instance` property. Supports two-way conversion. | None |

**Usage in XAML**:
- `BoolVis` key — `BoolToVisibilityConverter` (used in both MainWindow and Views)
- `NullVis` key — `NullToVisibilityConverter` (used in WeatherView)
- `PctConv` key — `DoubleToPercentConverter` (used in CompressionView)
- `StringToVisibilityConverter.Instance` — referenced via `x:Static` in CompressionView

---

## MainWindow — Shell & Navigation

`MainWindow.xaml` defines the application shell with a two-column layout:

| Column | Width | Content |
|---|---|---|
| Sidebar (Column 0) | 230px fixed | Dark background (`#1A252F`) with app title "⚡ Dual Module / Desktop App", two navigation RadioButtons, and active module indicator |
| Content (Column 1) | * (remaining) | `ContentControl` bound to `CurrentView` — auto-resolves to the correct View via DataTemplate |

**Navigation mechanism**:
- Two `RadioButton` controls styled as `NavButton` (custom ControlTemplate with hover/checked states).
- Each RadioButton invokes a command on `MainViewModel`:
  - "📦 Compression" → `SwitchToCompressionCommand`
  - "🌤️ Weather" → `SwitchToWeatherCommand`
- `MainViewModel` swaps `CurrentView` between `CompressionVm` and `WeatherVm`.
- The `ContentControl` automatically displays the correct `UserControl` via implicit `DataTemplate` resolution.
- The sidebar shows the currently active module name in blue (`#4A6CF7`).

---

## Application Lifecycle

### Startup (`App.OnStartup`)

1. Build `ServiceCollection` with all services and ViewModels.
2. Build `ServiceProvider`.
3. Resolve `MainViewModel` (which internally receives `CompressionViewModel` and `WeatherViewModel`).
4. Create `MainWindow` with `DataContext = mainVm`.
5. Show the window.

### Exit (`App.OnExit`)

1. Dispose the `ServiceProvider` (disposes `CompressionService`, `WeatherService`'s `HttpClient`, etc.).
2. Call base `OnExit`.

---

## Configuration & API Keys

The OpenWeatherMap API key is currently **hardcoded** in `WeatherService.cs`:

```csharp
private const string ApiKey = "51f2d8f957ffcabdd2ef1e89a1cdab4d";
```

> **Note**: This should be moved to a configuration file (e.g., `appsettings.json`) or environment variable for production use. The current key appears to be a placeholder.

---

## Design System

The app uses a consistent visual design across both modules:

| Element | Style |
|---|---|
| **Sidebar** | Dark (`#1A252F`) with white/gray text, blue accent |
| **Cards** | White background, 12px corner radius, 20px padding, subtle drop shadow |
| **Primary Button** | Blue (`#4A6CF7`), white text, 8px radius, hover: `#3A5CE5`, disabled: `#A0A0A0` |
| **Danger Button** | Red (`#E74C3C`), white text, 6px radius, hover: `#C0392B` |
| **Input Box** | Light gray background (`#FAFAFA`), `#DDD` border, 14px font |
| **Field Labels** | 13px, `#666` foreground |
| **Accent Colors** | Blue `#4A6CF7` (temperature/primary), Green `#27AE60` (humidity), Orange `#F39C12` (wind), Red `#E74C3C` (errors) |

---

## Build & Run

### Prerequisites

- .NET 10 SDK (preview)
- Windows OS (WPF + WinForms required)

### Commands

```bash
# Restore dependencies
dotnet restore

# Build
dotnet build

# Run
dotnet run
```

### Publish

```bash
dotnet publish -c Release -r win-x64 --self-contained
```

---

## File-by-File Reference

| File | Lines | Responsibility |
|---|---|---|
| `App.xaml` | 10 | Application XAML with `Startup="OnStartup"` event |
| `App.xaml.cs` | 39 | DI container setup, startup/exit lifecycle |
| `AssemblyInfo.cs` | 11 | `ThemeInfo` attribute for WPF resource resolution |
| `DualModuleApp.csproj` | 20 | Project config: .NET 10, WPF, WinForms, NuGet packages |
| `MainWindow.xaml` | 82 | Shell window: sidebar + ContentControl + DataTemplates + styles |
| `MainWindow.xaml.cs` | 14 | Code-behind: `InitializeComponent` only |
| `Converters/Converters.cs` | 72 | 5 value converters for XAML bindings |
| `Models/CompressionTask.cs` | 19 | `CompressionMode` enum + `CompressionTask` model class |
| `Models/WeatherData.cs` | 39 | `WeatherData`, `CityWeatherSummary`, `ForecastItem` models |
| `Services/CompressionService.cs` | 172 | `CompressFolderAsync`, `ExtractZipAsync`, `FormatSize` |
| `Services/WeatherService.cs` | 128 | `GetCurrentWeatherAsync`, `GetForecastAsync` + private JSON models |
| `ViewModels/MainViewModel.cs` | 42 | Navigation: `CurrentView`, `SwitchToCompression/Weather` |
| `ViewModels/CompressionViewModel.cs` | 198 | Compression state, browse/execute/cancel commands, validation |
| `ViewModels/WeatherViewModel.cs` | 236 | Weather state, search/remove/clear commands, chart management |
| `Views/CompressionView.xaml` | 160 | Compression UI: mode toggle, paths, progress, result |
| `Views/CompressionView.xaml.cs` | 13 | Code-behind: `InitializeComponent` only |
| `Views/WeatherView.xaml` | 218 | Weather UI: search, current weather, charts, city list |
| `Views/WeatherView.xaml.cs` | 12 | Code-behind: `InitializeComponent` only |

---

## Known Considerations

1. **API Key Security** — The OpenWeatherMap API key is hardcoded in `WeatherService.cs`. Move to configuration for production.
2. **No Unit Tests** — The project currently has no test project.
3. **No Error Boundary on Startup** — If DI resolution fails, the app crashes without user-friendly feedback.
4. **Forecast Silently Fails** — Forecast API errors are swallowed in `WeatherViewModel.SearchCityAsync`. Consider surfacing a warning.
5. **RecentTasks Not Persisted** — The compression history (`RecentTasks`) is in-memory only and lost on app close.
6. **No Rate Limiting** — No throttling on weather API calls; rapid searches could hit OpenWeatherMap rate limits.
