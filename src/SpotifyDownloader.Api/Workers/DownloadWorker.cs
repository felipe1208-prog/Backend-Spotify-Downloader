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
        int maxConcurrency = Math.Clamp(_options.MaxConcurrentTracks, 1, 4);
        using var semaphore = new SemaphoreSlim(maxConcurrency);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            stoppingToken,
            job.Cancellation.Token);

        IEnumerable<Task> tasks = job.Tracks.Select(async track =>
        {
            try
            {
                await semaphore.WaitAsync(linkedCts.Token);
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
                if (linkedCts.Token.IsCancellationRequested)
                {
                    if (track.Status is TrackDownloadStatus.Pending or TrackDownloadStatus.Downloading)
                    {
                        track.Status = TrackDownloadStatus.Cancelled;
                    }
                    return;
                }

                track.Status = TrackDownloadStatus.Downloading;
                AudioDownloadResult result = await _audioDownloader.DownloadTrackAsync(
                    track,
                    job.WorkingDirectory,
                    linkedCts.Token);

                track.FilePath = result.FilePath;
                track.FileName = result.FileName;
                track.ContentType = result.ContentType;
                track.Status = TrackDownloadStatus.Completed;
            }
            catch (OperationCanceledException) when (job.Cancellation.IsCancellationRequested)
            {
                track.Status = TrackDownloadStatus.Cancelled;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Error descargando canción {Title}", track.Title);
                track.Status = TrackDownloadStatus.Failed;
                track.ErrorMessage = ex.Message;
            }
            finally
            {
                semaphore.Release();
            }
        });

        await Task.WhenAll(tasks);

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
}
