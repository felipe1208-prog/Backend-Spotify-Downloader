namespace SpotifyDownloader.Api.Services.Interfaces;

public interface IDownloadQueue
{
    ValueTask EnqueueAsync(Guid jobId, CancellationToken cancellationToken = default);
    ValueTask<Guid> DequeueAsync(CancellationToken cancellationToken);
}
