using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SpotifyDownloader.Api.DTOs;
using SpotifyDownloader.Api.Models;
using SpotifyDownloader.Api.Options;
using SpotifyDownloader.Api.Services.Interfaces;
using SpotifyDownloader.Api.Utils;

namespace SpotifyDownloader.Api.Controllers;

[ApiController]
[Route("api/downloads")]
public class DownloadsController : ControllerBase
{
    private readonly IDownloadJobStore _jobStore;
    private readonly IDownloadQueue _queue;
    private readonly IAudioDownloaderService _audioDownloader;
    private readonly DownloaderOptions _options;

    public DownloadsController(
        IDownloadJobStore jobStore,
        IDownloadQueue queue,
        IAudioDownloaderService audioDownloader,
        IOptions<DownloaderOptions> options)
    {
        _jobStore = jobStore;
        _queue = queue;
        _audioDownloader = audioDownloader;
        _options = options.Value;
    }

    [HttpGet("health")]
    public IActionResult Health()
    {
        ToolsHealthStatus tools = _audioDownloader.CheckToolsAvailability();
        return Ok(new
        {
            status = "ok",
            ytDlpAvailable = tools.YtDlpAvailable,
            ffmpegAvailable = tools.FfmpegAvailable,
            denoAvailable = tools.DenoAvailable,
            cookiesConfigured = tools.CookiesConfigured
        });
    }

    [HttpGet("diagnostics")]
    public IActionResult Diagnostics()
    {
        return Ok(new
        {
            tools = _audioDownloader.CheckToolsAvailability(),
            recentErrors = _audioDownloader.GetRecentAttemptErrors()
        });
    }

    [HttpPost("jobs")]
    public async Task<ActionResult<DownloadJobStatusDto>> CreateJob(
        [FromBody] CreateDownloadJobRequest request,
        CancellationToken cancellationToken)
    {
        Guid jobId = Guid.NewGuid();
        string baseTemp = string.IsNullOrWhiteSpace(_options.TempDirectory)
            ? Path.Combine(Path.GetTempPath(), "SpotifyDownloaderJobs")
            : _options.TempDirectory;

        string workingDir = Path.Combine(baseTemp, jobId.ToString("N"));
        Directory.CreateDirectory(workingDir);

        var job = new DownloadJob
        {
            JobId = jobId,
            FolderName = FileNameSanitizer.Sanitize(request.FolderName, "Descargas Spotify"),
            WorkingDirectory = workingDir,
            BatchSize = Math.Max(1, _options.BatchSize),
            PauseSecondsBetweenBatches = Math.Max(0, _options.PauseSecondsBetweenBatches),
            Tracks = request.Tracks.Select(t => new DownloadTrackItem
            {
                Id = t.Id,
                Title = t.Title,
                Artist = t.Artist,
                Album = t.Album,
                DurationMs = t.DurationMs
            }).ToList()
        };

        _jobStore.Add(job);
        await _queue.EnqueueAsync(job.JobId, cancellationToken);

        return AcceptedAtAction(nameof(GetJobStatus), new { jobId = job.JobId }, MapToDto(job));
    }

    [HttpGet("jobs/{jobId:guid}")]
    public ActionResult<DownloadJobStatusDto> GetJobStatus(Guid jobId)
    {
        DownloadJob? job = _jobStore.Get(jobId);
        if (job is null)
        {
            return NotFound(new { message = "No encontramos ese trabajo de descarga." });
        }

        job.TouchPoll();
        return Ok(MapToDto(job));
    }

    [HttpGet("jobs/{jobId:guid}/tracks/{trackId}/file")]
    public IActionResult DownloadTrackFile(Guid jobId, string trackId)
    {
        DownloadJob? job = _jobStore.Get(jobId);
        if (job is null)
        {
            return NotFound(new { message = "La descarga ya expiró o no existe." });
        }

        DownloadTrackItem? track = job.Tracks.FirstOrDefault(t => t.Id == trackId);
        if (track is null ||
            track.Status != TrackDownloadStatus.Completed ||
            string.IsNullOrEmpty(track.FilePath) ||
            !System.IO.File.Exists(track.FilePath))
        {
            return NotFound(new { message = "El archivo de esa canción todavía no está disponible." });
        }

        return PhysicalFile(
            track.FilePath,
            track.ContentType ?? "application/octet-stream",
            track.FileName ?? "cancion.m4a");
    }

    [HttpPost("jobs/{jobId:guid}/cancel")]
    public ActionResult<DownloadJobStatusDto> CancelJob(Guid jobId)
    {
        DownloadJob? job = _jobStore.Get(jobId);
        if (job is null)
        {
            return NotFound(new { message = "No encontramos ese trabajo de descarga." });
        }

        if (job.Status is JobStatus.Queued or JobStatus.Processing)
        {
            job.Cancellation.Cancel();
            job.Status = JobStatus.Cancelled;

            foreach (DownloadTrackItem track in job.Tracks)
            {
                if (track.Status is TrackDownloadStatus.Pending or TrackDownloadStatus.Downloading)
                {
                    track.Status = TrackDownloadStatus.Cancelled;
                }
            }
        }

        return Ok(MapToDto(job));
    }

    [HttpDelete("jobs/{jobId:guid}/tracks/{trackId}/file")]
    public IActionResult DeleteTrackFile(Guid jobId, string trackId)
    {
        DownloadJob? job = _jobStore.Get(jobId);
        if (job is null)
        {
            return NoContent();
        }

        DownloadTrackItem? track = job.Tracks.FirstOrDefault(t => t.Id == trackId);
        if (track is not null && !string.IsNullOrEmpty(track.FilePath))
        {
            try
            {
                if (System.IO.File.Exists(track.FilePath))
                {
                    System.IO.File.Delete(track.FilePath);
                }
            }
            catch
            {
                // Si el archivo está bloqueado temporalmente, JobCleanupWorker lo limpiará después.
            }

            track.FilePath = null;
        }

        return NoContent();
    }

    private DownloadJobStatusDto MapToDto(DownloadJob job)
    {
        int queuePosition = CalculateQueuePosition(job);

        return new DownloadJobStatusDto
        {
            JobId = job.JobId,
            FolderName = job.FolderName,
            Status = job.Status.ToString(),
            ProgressPercent = job.ProgressPercent,
            QueuePosition = queuePosition,
            CurrentBatch = job.CurrentBatch,
            TotalBatches = job.TotalBatches,
            IsPausedBetweenBatches = job.IsPausedBetweenBatches,
            BatchPauseRemainingSeconds = job.BatchPauseRemainingSeconds,
            EstimatedRemainingSeconds = job.EstimatedRemainingSeconds,
            Tracks = job.Tracks.Select(t => new DownloadTrackStatusDto
            {
                Id = t.Id,
                Title = t.Title,
                Artist = t.Artist,
                Status = t.Status.ToString(),
                ProgressPercent = t.ProgressPercent,
                StageText = t.StageText,
                FileName = t.FileName,
                ErrorMessage = t.ErrorMessage
            }).ToList()
        };
    }

    private int CalculateQueuePosition(DownloadJob job)
    {
        if (job.Status != JobStatus.Queued)
        {
            return 0;
        }

        IEnumerable<DownloadJob> allJobs = _jobStore.GetAll();
        bool hasProcessingJob = allJobs.Any(j => j.Status == JobStatus.Processing);
        int queuedAheadOrSelf = allJobs.Count(j =>
            j.Status == JobStatus.Queued &&
            j.CreatedAtUtc <= job.CreatedAtUtc);

        return queuedAheadOrSelf + (hasProcessingJob ? 1 : 0);
    }
}
