using SpotifyDownloader.Api.Models;

namespace SpotifyDownloader.Api.Services.Interfaces;

public record AudioDownloadResult(string FilePath, string FileName, string ContentType);

public record ToolsHealthStatus(bool YtDlpAvailable, bool FfmpegAvailable);

public interface IAudioDownloaderService
{
    ToolsHealthStatus CheckToolsAvailability();

    Task<AudioDownloadResult> DownloadTrackAsync(
        DownloadTrackItem track,
        string destinationDirectory,
        CancellationToken cancellationToken);
}
