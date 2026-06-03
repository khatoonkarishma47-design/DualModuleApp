namespace DualModuleApp.Models;

public enum CompressionMode { Compress, Extract }

public class CompressionTask
{
    public string SourcePath { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public CompressionMode Mode { get; set; }
    public double ProgressPercent { get; set; }
    public string StatusMessage { get; set; } = string.Empty;
    public bool IsComplete { get; set; }
    public bool HasError { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public long OriginalSizeBytes { get; set; }
    public long CompressedSizeBytes { get; set; }
    public TimeSpan ElapsedTime { get; set; }
}
