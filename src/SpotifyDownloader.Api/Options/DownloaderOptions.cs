namespace SpotifyDownloader.Api.Options;

public class DownloaderOptions
{
    public const string SectionName = "Downloader";

    public string YtDlpPath { get; set; } = "yt-dlp";
    public string FfmpegPath { get; set; } = "ffmpeg";
    public string TempDirectory { get; set; } = string.Empty;
    public int FileRetentionMinutes { get; set; } = 30;
    public int MaxConcurrentTracks { get; set; } = 2;
}
