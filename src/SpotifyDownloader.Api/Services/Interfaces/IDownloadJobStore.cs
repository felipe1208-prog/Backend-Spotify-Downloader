using SpotifyDownloader.Api.Models;

namespace SpotifyDownloader.Api.Services.Interfaces;

public interface IDownloadJobStore
{
    void Add(DownloadJob job);
    DownloadJob? Get(Guid jobId);
    IReadOnlyCollection<DownloadJob> GetAll();
    void Remove(Guid jobId);
}
