namespace SpotifyDownloader.Api.Models;

public class DownloadJob
{
    public Guid JobId { get; set; } = Guid.NewGuid();
    public string FolderName { get; set; } = string.Empty;
    public string WorkingDirectory { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public JobStatus Status { get; set; } = JobStatus.Queued;
    public List<DownloadTrackItem> Tracks { get; set; } = [];
    public CancellationTokenSource Cancellation { get; } = new();

    public int ProgressPercent
    {
        get
        {
            if (Tracks.Count == 0)
            {
                return 0;
            }

            int finishedCount = Tracks.Count(t =>
                t.Status == TrackDownloadStatus.Completed ||
                t.Status == TrackDownloadStatus.Failed ||
                t.Status == TrackDownloadStatus.Cancelled);

            return (int)Math.Round((double)finishedCount / Tracks.Count * 100);
        }
    }
}
