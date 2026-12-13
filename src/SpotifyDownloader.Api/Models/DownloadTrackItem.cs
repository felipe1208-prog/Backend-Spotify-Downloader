namespace SpotifyDownloader.Api.Models;

public class DownloadTrackItem
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public int DurationMs { get; set; }
    public TrackDownloadStatus Status { get; set; } = TrackDownloadStatus.Pending;
    public int ProgressPercent { get; set; }
    public string StageText { get; set; } = string.Empty;
    public string? FilePath { get; set; }
    public string? FileName { get; set; }
    public string? ContentType { get; set; }
    public string? ErrorMessage { get; set; }
}
