namespace SpotifyDownloader.Api.Options;

public class DownloaderOptions
{
    public const string SectionName = "Downloader";

    public string YtDlpPath { get; set; } = "yt-dlp";
    public string FfmpegPath { get; set; } = "ffmpeg";
    public string DenoPath { get; set; } = "deno";
    public string YoutubeCookiesBase64 { get; set; } = string.Empty;
    public bool PreferSoundCloudFirst { get; set; }
    public string TempDirectory { get; set; } = string.Empty;
    public int FileRetentionMinutes { get; set; } = 30;
    public int MaxConcurrentTracks { get; set; } = 2;
    public int BatchSize { get; set; } = 50;
    public int PauseSecondsBetweenBatches { get; set; } = 15;
    public int ClientAbandonTimeoutMinutes { get; set; } = 5;
}
