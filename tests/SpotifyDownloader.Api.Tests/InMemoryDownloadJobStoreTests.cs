using SpotifyDownloader.Api.Models;
using SpotifyDownloader.Api.Services;

namespace SpotifyDownloader.Api.Tests;

public class InMemoryDownloadJobStoreTests
{
    [Fact]
    public void Store_AddsGetsListsAndRemovesJobsCorrectly()
    {
        var store = new InMemoryDownloadJobStore();
        var job = new DownloadJob { FolderName = "Pendrive Viaje" };

        store.Add(job);

        DownloadJob? fetched = store.Get(job.JobId);
        Assert.NotNull(fetched);
        Assert.Equal("Pendrive Viaje", fetched.FolderName);
        Assert.Single(store.GetAll());

        store.Remove(job.JobId);

        Assert.Null(store.Get(job.JobId));
        Assert.Empty(store.GetAll());
    }
}
