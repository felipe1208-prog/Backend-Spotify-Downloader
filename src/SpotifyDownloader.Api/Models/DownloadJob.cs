namespace SpotifyDownloader.Api.Models;

public class DownloadJob
{
    public Guid JobId { get; set; } = Guid.NewGuid();
    public string FolderName { get; set; } = string.Empty;
    public string WorkingDirectory { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastPolledAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessingStartedAtUtc { get; set; }
    public JobStatus Status { get; set; } = JobStatus.Queued;
    public List<DownloadTrackItem> Tracks { get; set; } = [];
    public CancellationTokenSource Cancellation { get; } = new();

    public void TouchPoll()
    {
        LastPolledAtUtc = DateTime.UtcNow;
    }

    public int BatchSize { get; set; } = 50;
    public int PauseSecondsBetweenBatches { get; set; } = 15;
    public int CurrentBatch { get; set; } = 1;
    public bool IsPausedBetweenBatches { get; set; }
    public int BatchPauseRemainingSeconds { get; set; }
    public int TotalPauseSecondsElapsed { get; set; }

    public int TotalBatches
    {
        get
        {
            if (Tracks.Count == 0)
            {
                return 1;
            }

            int safeBatchSize = Math.Max(1, BatchSize);
            return (int)Math.Ceiling((double)Tracks.Count / safeBatchSize);
        }
    }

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

    public int EstimatedRemainingSeconds
    {
        get
        {
            if (Status is JobStatus.Completed or JobStatus.CompletedWithErrors or JobStatus.Failed or JobStatus.Cancelled)
            {
                return 0;
            }

            int finishedCount = Tracks.Count(t =>
                t.Status == TrackDownloadStatus.Completed ||
                t.Status == TrackDownloadStatus.Failed ||
                t.Status == TrackDownloadStatus.Cancelled);

            int remainingTracks = Tracks.Count - finishedCount;
            if (remainingTracks <= 0)
            {
                return 0;
            }

            double secondsPerTrack = 10.0;
            if (ProcessingStartedAtUtc.HasValue && finishedCount > 0)
            {
                double elapsedActive =
                    (DateTime.UtcNow - ProcessingStartedAtUtc.Value).TotalSeconds - TotalPauseSecondsElapsed;

                if (elapsedActive > 1.0)
                {
                    secondsPerTrack = Math.Clamp(elapsedActive / finishedCount, 2.0, 45.0);
                }
            }

            int futureBatchesCount = Math.Max(0, TotalBatches - CurrentBatch);
            int futurePauseSeconds = IsPausedBetweenBatches
                ? Math.Max(0, futureBatchesCount - 1) * Math.Max(0, PauseSecondsBetweenBatches)
                : futureBatchesCount * Math.Max(0, PauseSecondsBetweenBatches);

            double totalRemaining =
                (remainingTracks * secondsPerTrack) +
                Math.Max(0, BatchPauseRemainingSeconds) +
                futurePauseSeconds;

            return (int)Math.Ceiling(Math.Max(1.0, totalRemaining));
        }
    }
}
