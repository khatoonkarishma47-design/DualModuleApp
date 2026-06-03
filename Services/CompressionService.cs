using System.IO;
using System.IO.Compression;
using DualModuleApp.Models;
using CompMode = DualModuleApp.Models.CompressionMode;

namespace DualModuleApp.Services;

public class CompressionService
{
    public async Task<CompressionTask> CompressFolderAsync(string sourceFolder, string destinationZip, IProgress<double> progress, CancellationToken ct)
    {
        var task = new CompressionTask
        {
            SourcePath = sourceFolder,
            DestinationPath = destinationZip,
            Mode = CompMode.Compress
        };

        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            if (!Directory.Exists(sourceFolder))
                throw new DirectoryNotFoundException($"Source folder not found: {sourceFolder}");

            task.OriginalSizeBytes = Directory.EnumerateFiles(sourceFolder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);

            var files = Directory.EnumerateFiles(sourceFolder, "*", SearchOption.AllDirectories).ToList();
            var totalFiles = files.Count;
            var processed = 0;

            using var fs = new FileStream(destinationZip, FileMode.Create);
            using var archive = new ZipArchive(fs, ZipArchiveMode.Create);

            foreach (var file in files)
            {
                ct.ThrowIfCancellationRequested();

                var entryName = Path.GetRelativePath(sourceFolder, file);
                var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);

                using var sourceStream = File.OpenRead(file);
                using var entryStream = entry.Open();
                await sourceStream.CopyToAsync(entryStream, ct);

                processed++;
                var pct = (double)processed / totalFiles * 100;
                progress.Report(pct);
                task.ProgressPercent = pct;
                task.StatusMessage = $"Compressing {Path.GetFileName(file)} ({processed}/{totalFiles})";
            }

            sw.Stop();
            task.CompressedSizeBytes = new FileInfo(destinationZip).Length;
            task.IsComplete = true;
            task.HasError = false;
            task.StatusMessage = $"Compressed {totalFiles} files successfully";
            task.ElapsedTime = sw.Elapsed;
            task.ProgressPercent = 100;
            progress.Report(100);
        }
        catch (OperationCanceledException)
        {
            task.HasError = true;
            task.ErrorMessage = "Operation was cancelled.";
            task.StatusMessage = "Cancelled";
            sw.Stop();
            task.ElapsedTime = sw.Elapsed;
            if (File.Exists(destinationZip)) File.Delete(destinationZip);
        }
        catch (Exception ex)
        {
            task.HasError = true;
            task.ErrorMessage = ex.Message;
            task.StatusMessage = $"Error: {ex.Message}";
            sw.Stop();
            task.ElapsedTime = sw.Elapsed;
        }

        return task;
    }

    public async Task<CompressionTask> ExtractZipAsync(string sourceZip, string destinationFolder, IProgress<double> progress, CancellationToken ct)
    {
        var task = new CompressionTask
        {
            SourcePath = sourceZip,
            DestinationPath = destinationFolder,
            Mode = CompMode.Extract
        };

        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            if (!File.Exists(sourceZip))
                throw new FileNotFoundException($"ZIP file not found: {sourceZip}");

            task.OriginalSizeBytes = new FileInfo(sourceZip).Length;

            using var archive = ZipFile.OpenRead(sourceZip);
            var totalEntries = archive.Entries.Count;
            var processed = 0;

            Directory.CreateDirectory(destinationFolder);

            foreach (var entry in archive.Entries)
            {
                ct.ThrowIfCancellationRequested();

                var destinationPath = Path.Combine(destinationFolder, entry.FullName);
                var directoryPath = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrEmpty(directoryPath))
                    Directory.CreateDirectory(directoryPath);

                if (entry.Length > 0)
                {
                    using var sourceStream = entry.Open();
                    using var destStream = new FileStream(destinationPath, FileMode.Create);
                    await sourceStream.CopyToAsync(destStream, ct);
                }

                processed++;
                var pct = (double)processed / totalEntries * 100;
                progress.Report(pct);
                task.ProgressPercent = pct;
                task.StatusMessage = $"Extracting {entry.Name} ({processed}/{totalEntries})";
            }

            sw.Stop();
            task.CompressedSizeBytes = Directory.EnumerateFiles(destinationFolder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
            task.IsComplete = true;
            task.HasError = false;
            task.StatusMessage = $"Extracted {totalEntries} entries successfully";
            task.ElapsedTime = sw.Elapsed;
            task.ProgressPercent = 100;
            progress.Report(100);
        }
        catch (OperationCanceledException)
        {
            task.HasError = true;
            task.ErrorMessage = "Operation was cancelled.";
            task.StatusMessage = "Cancelled";
            sw.Stop();
            task.ElapsedTime = sw.Elapsed;
        }
        catch (Exception ex)
        {
            task.HasError = true;
            task.ErrorMessage = ex.Message;
            task.StatusMessage = $"Error: {ex.Message}";
            sw.Stop();
            task.ElapsedTime = sw.Elapsed;
        }

        return task;
    }

    public string FormatSize(long bytes)
    {
        string[] suffixes = ["B", "KB", "MB", "GB"];
        var order = 0;
        double size = bytes;
        while (size >= 1024 && order < suffixes.Length - 1)
        {
            order++;
            size /= 1024;
        }
        return $"{size:0.##} {suffixes[order]}";
    }
}
