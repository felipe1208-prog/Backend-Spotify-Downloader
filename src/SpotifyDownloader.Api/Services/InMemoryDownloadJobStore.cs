using System.Collections.Concurrent;
using SpotifyDownloader.Api.Models;
using SpotifyDownloader.Api.Services.Interfaces;

namespace SpotifyDownloader.Api.Services;

public class InMemoryDownloadJobStore : IDownloadJobStore
{
    private readonly ConcurrentDictionary<Guid, DownloadJob> _jobs = new();

    public void Add(DownloadJob job)
    {
        _jobs[job.JobId] = job;
    }

    public DownloadJob? Get(Guid jobId)
    {
        _jobs.TryGetValue(jobId, out DownloadJob? job);
        return job;
    }

    public IReadOnlyCollection<DownloadJob> GetAll()
    {
        return _jobs.Values.ToList();
    }

    public void Remove(Guid jobId)
    {
        _jobs.TryRemove(jobId, out _);
    }
}
