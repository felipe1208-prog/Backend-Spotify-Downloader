namespace SpotifyDownloader.Api.Models;

public enum JobStatus
{
    Queued,
    Processing,
    Completed,
    CompletedWithErrors,
    Failed,
    Cancelled
}

public enum TrackDownloadStatus
{
    Pending,
    Downloading,
    Completed,
    Failed,
    Cancelled
}
