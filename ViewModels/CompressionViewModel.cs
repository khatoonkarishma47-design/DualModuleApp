using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DualModuleApp.Models;
using DualModuleApp.Services;

namespace DualModuleApp.ViewModels;

public partial class CompressionViewModel : ObservableObject
{
    private readonly CompressionService _compressionService;
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    private string _sourcePath = string.Empty;

    [ObservableProperty]
    private string _destinationPath = string.Empty;

    [ObservableProperty]
    private double _progressPercent;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isCompressMode = true;

    [ObservableProperty]
    private string _validationError = string.Empty;

    [ObservableProperty]
    private string _resultSummary = string.Empty;

    [ObservableProperty]
    private bool _hasResult;

    [ObservableProperty]
    private bool _canCancel;

    public ObservableCollection<CompressionTask> RecentTasks { get; } = [];

    public CompressionViewModel(CompressionService compressionService)
    {
        _compressionService = compressionService;
    }

    partial void OnIsCompressModeChanged(bool value)
    {
        ResultSummary = string.Empty;
        HasResult = false;
        ValidationError = string.Empty;
    }

    [RelayCommand]
    private void BrowseSource()
    {
        ValidationError = string.Empty;
        if (IsCompressMode)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Select folder to compress" };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                SourcePath = dialog.SelectedPath;
        }
        else
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP files (*.zip)|*.zip", Title = "Select ZIP file to extract" };
            if (dialog.ShowDialog() == true)
                SourcePath = dialog.FileName;
        }
    }

    [RelayCommand]
    private void BrowseDestination()
    {
        ValidationError = string.Empty;
        if (IsCompressMode)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP files (*.zip)|*.zip", Title = "Save compressed ZIP as", FileName = Path.GetFileName(SourcePath) + ".zip" };
            if (dialog.ShowDialog() == true)
                DestinationPath = dialog.FileName;
        }
        else
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Select extraction destination" };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                DestinationPath = dialog.SelectedPath;
        }
    }

    private bool Validate()
    {
        if (string.IsNullOrWhiteSpace(SourcePath))
        {
            ValidationError = IsCompressMode ? "Please select a source folder" : "Please select a ZIP file";
            return false;
        }

        if (IsCompressMode && !Directory.Exists(SourcePath))
        {
            ValidationError = "Source folder does not exist";
            return false;
        }

        if (!IsCompressMode && !File.Exists(SourcePath))
        {
            ValidationError = "ZIP file does not exist";
            return false;
        }

        if (string.IsNullOrWhiteSpace(DestinationPath))
        {
            ValidationError = IsCompressMode ? "Please specify destination ZIP file" : "Please select extraction folder";
            return false;
        }

        if (IsCompressMode && !DestinationPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            ValidationError = "Destination must be a .zip file";
            return false;
        }

        ValidationError = string.Empty;
        return true;
    }

    [RelayCommand]
    private async Task ExecuteAsync()
    {
        if (!Validate()) return;

        IsBusy = true;
        CanCancel = true;
        ProgressPercent = 0;
        StatusMessage = IsCompressMode ? "Compressing..." : "Extracting...";
        ResultSummary = string.Empty;
        HasResult = false;
        _cts = new CancellationTokenSource();

        var progress = new Progress<double>(p =>
        {
            ProgressPercent = p;
        });

        try
        {
            CompressionTask result;
            if (IsCompressMode)
                result = await _compressionService.CompressFolderAsync(SourcePath, DestinationPath, progress, _cts.Token);
            else
                result = await _compressionService.ExtractZipAsync(SourcePath, DestinationPath, progress, _cts.Token);

            if (result.HasError)
            {
                StatusMessage = result.ErrorMessage;
                ResultSummary = $"Error: {result.ErrorMessage}";
            }
            else
            {
                StatusMessage = result.StatusMessage;
                var ratio = IsCompressMode && result.OriginalSizeBytes > 0
                    ? $" | Ratio: {(double)result.CompressedSizeBytes / result.OriginalSizeBytes * 100:F1}%"
                    : "";
                ResultSummary = IsCompressMode
                    ? $"Compressed {_compressionService.FormatSize(result.OriginalSizeBytes)} → {_compressionService.FormatSize(result.CompressedSizeBytes)}{ratio} | Time: {result.ElapsedTime.TotalSeconds:F1}s"
                    : $"Extracted {_compressionService.FormatSize(result.OriginalSizeBytes)} → {_compressionService.FormatSize(result.CompressedSizeBytes)} | Time: {result.ElapsedTime.TotalSeconds:F1}s";
                HasResult = true;
                RecentTasks.Insert(0, result);
                if (RecentTasks.Count > 10) RecentTasks.RemoveAt(RecentTasks.Count - 1);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
            ResultSummary = ex.Message;
        }
        finally
        {
            IsBusy = false;
            CanCancel = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _cts?.Cancel();
        CanCancel = false;
        StatusMessage = "Cancelling...";
    }
}
