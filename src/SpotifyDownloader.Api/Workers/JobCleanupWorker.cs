using Microsoft.Extensions.Options;
using SpotifyDownloader.Api.Models;
using SpotifyDownloader.Api.Options;
using SpotifyDownloader.Api.Services.Interfaces;

namespace SpotifyDownloader.Api.Workers;

public class JobCleanupWorker : BackgroundService
{
    private readonly IDownloadJobStore _jobStore;
    private readonly DownloaderOptions _options;
    private readonly ILogger<JobCleanupWorker> _logger;

    public JobCleanupWorker(
        IDownloadJobStore jobStore,
        IOptions<DownloaderOptions> options,
        ILogger<JobCleanupWorker> logger)
    {
        _jobStore = jobStore;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            CleanupExpiredJobs();
        }
    }

    private void CleanupExpiredJobs()
    {
        int retentionMinutes = Math.Max(5, _options.FileRetentionMinutes);
        DateTime cutoff = DateTime.UtcNow.AddMinutes(-retentionMinutes);

        foreach (DownloadJob job in _jobStore.GetAll())
        {
            if (job.Status is JobStatus.Queued or JobStatus.Processing)
            {
                continue;
            }

            if (job.CreatedAtUtc >= cutoff)
            {
                continue;
            }

            try
            {
                job.Cancellation.Dispose();
                if (Directory.Exists(job.WorkingDirectory))
                {
                    Directory.Delete(job.WorkingDirectory, recursive: true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo borrar la carpeta temporal {Dir}", job.WorkingDirectory);
            }

            _jobStore.Remove(job.JobId);
        }
    }
}
