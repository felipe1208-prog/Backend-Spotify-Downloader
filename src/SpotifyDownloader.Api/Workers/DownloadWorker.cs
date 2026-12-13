using Microsoft.Extensions.Options;
using SpotifyDownloader.Api.Models;
using SpotifyDownloader.Api.Options;
using SpotifyDownloader.Api.Services.Interfaces;

namespace SpotifyDownloader.Api.Workers;

public class DownloadWorker : BackgroundService
{
    private readonly IDownloadQueue _queue;
    private readonly IDownloadJobStore _jobStore;
    private readonly IAudioDownloaderService _audioDownloader;
    private readonly DownloaderOptions _options;
    private readonly ILogger<DownloadWorker> _logger;

    public DownloadWorker(
        IDownloadQueue queue,
        IDownloadJobStore jobStore,
        IAudioDownloaderService audioDownloader,
        IOptions<DownloaderOptions> options,
        ILogger<DownloadWorker> logger)
    {
        _queue = queue;
        _jobStore = jobStore;
        _audioDownloader = audioDownloader;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            Guid jobId;
            try
            {
                jobId = await _queue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await ProcessJobAsync(jobId, stoppingToken);
        }
    }

    private async Task ProcessJobAsync(Guid jobId, CancellationToken stoppingToken)
    {
        DownloadJob? job = _jobStore.Get(jobId);
        if (job is null || job.Status == JobStatus.Cancelled || job.Cancellation.IsCancellationRequested)
        {
            return;
        }

        job.Status = JobStatus.Processing;
        job.ProcessingStartedAtUtc = DateTime.UtcNow;

        int maxConcurrency = Math.Clamp(_options.MaxConcurrentTracks, 1, 4);
        int batchSize = Math.Max(1, job.BatchSize);
        int pauseSeconds = Math.Clamp(job.PauseSecondsBetweenBatches, 0, 120);

        using var semaphore = new SemaphoreSlim(maxConcurrency);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            stoppingToken,
            job.Cancellation.Token);

        DownloadTrackItem[][] batches = job.Tracks.Chunk(batchSize).ToArray();

        for (int batchIndex = 0; batchIndex < batches.Length; batchIndex++)
        {
            if (linkedCts.Token.IsCancellationRequested)
            {
                break;
            }

            job.CurrentBatch = batchIndex + 1;
            job.IsPausedBetweenBatches = false;
            job.BatchPauseRemainingSeconds = 0;

            DownloadTrackItem[] batchTracks = batches[batchIndex];
            await ProcessBatchAsync(job, batchTracks, semaphore, linkedCts.Token, stoppingToken);

            bool hasNextBatch = batchIndex < batches.Length - 1;
            if (hasNextBatch && !linkedCts.Token.IsCancellationRequested && pauseSeconds > 0)
            {
                await RunBatchCooldownAsync(job, pauseSeconds, linkedCts.Token);
            }
        }

        job.IsPausedBetweenBatches = false;
        job.BatchPauseRemainingSeconds = 0;

        if (job.Cancellation.IsCancellationRequested)
        {
            foreach (DownloadTrackItem track in job.Tracks)
            {
                if (track.Status is TrackDownloadStatus.Pending or TrackDownloadStatus.Downloading)
                {
                    track.Status = TrackDownloadStatus.Cancelled;
                }
            }

            job.Status = JobStatus.Cancelled;
            return;
        }

        int completedCount = job.Tracks.Count(t => t.Status == TrackDownloadStatus.Completed);
        int failedCount = job.Tracks.Count(t => t.Status == TrackDownloadStatus.Failed);

        job.Status = (completedCount, failedCount) switch
        {
            (> 0, 0) => JobStatus.Completed,
            (> 0, > 0) => JobStatus.CompletedWithErrors,
            _ => JobStatus.Failed
        };
    }

    private async Task ProcessBatchAsync(
        DownloadJob job,
        DownloadTrackItem[] batchTracks,
        SemaphoreSlim semaphore,
        CancellationToken linkedToken,
        CancellationToken stoppingToken)
    {
        IEnumerable<Task> tasks = batchTracks.Select(async track =>
        {
            try
            {
                await semaphore.WaitAsync(linkedToken);
            }
            catch (OperationCanceledException)
            {
                if (job.Cancellation.IsCancellationRequested &&
                    track.Status is TrackDownloadStatus.Pending or TrackDownloadStatus.Downloading)
                {
                    track.Status = TrackDownloadStatus.Cancelled;
                }
                return;
            }

            try
            {
                if (linkedToken.IsCancellationRequested)
                {
                    if (track.Status is TrackDownloadStatus.Pending or TrackDownloadStatus.Downloading)
                    {
                        track.Status = TrackDownloadStatus.Cancelled;
                    }
                    return;
                }

                track.Status = TrackDownloadStatus.Downloading;
                track.ProgressPercent = 5;
                track.StageText = "Iniciando...";
                AudioDownloadResult result = await _audioDownloader.DownloadTrackAsync(
                    track,
                    job.WorkingDirectory,
                    linkedToken);

                track.FilePath = result.FilePath;
                track.FileName = result.FileName;
                track.ContentType = result.ContentType;
                track.ProgressPercent = 92;
                track.StageText = "Lista para guardar";
                track.Status = TrackDownloadStatus.Completed;
            }
            catch (OperationCanceledException) when (job.Cancellation.IsCancellationRequested)
            {
                track.ProgressPercent = 0;
                track.StageText = string.Empty;
                track.Status = TrackDownloadStatus.Cancelled;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Error descargando canción {Title}", track.Title);
                track.ProgressPercent = 0;
                track.StageText = string.Empty;
                track.Status = TrackDownloadStatus.Failed;
                track.ErrorMessage = ex.Message;
            }
            finally
            {
                semaphore.Release();
            }
        });

        await Task.WhenAll(tasks);
    }

    private static async Task RunBatchCooldownAsync(
        DownloadJob job,
        int pauseSeconds,
        CancellationToken cancellationToken)
    {
        job.IsPausedBetweenBatches = true;

        for (int remaining = pauseSeconds; remaining > 0; remaining--)
        {
            job.BatchPauseRemainingSeconds = remaining;

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                job.TotalPauseSecondsElapsed++;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        job.IsPausedBetweenBatches = false;
        job.BatchPauseRemainingSeconds = 0;
    }
}
