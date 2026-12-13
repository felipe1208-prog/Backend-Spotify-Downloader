using SpotifyDownloader.Api.Models;

namespace SpotifyDownloader.Api.Tests;

public class DownloadJobTests
{
    [Fact]
    public void ProgressPercent_ReturnsZero_WhenNoTracksFinished()
    {
        var job = new DownloadJob
        {
            Tracks =
            [
                new DownloadTrackItem { Id = "1", Status = TrackDownloadStatus.Pending },
                new DownloadTrackItem { Id = "2", Status = TrackDownloadStatus.Downloading }
            ]
        };

        Assert.Equal(0, job.ProgressPercent);
    }

    [Fact]
    public void ProgressPercent_CountsCompletedFailedAndCancelledAsFinished()
    {
        var job = new DownloadJob
        {
            Tracks =
            [
                new DownloadTrackItem { Id = "1", Status = TrackDownloadStatus.Completed },
                new DownloadTrackItem { Id = "2", Status = TrackDownloadStatus.Failed },
                new DownloadTrackItem { Id = "3", Status = TrackDownloadStatus.Cancelled },
                new DownloadTrackItem { Id = "4", Status = TrackDownloadStatus.Pending }
            ]
        };

        Assert.Equal(75, job.ProgressPercent);
    }

    [Theory]
    [InlineData(50, 50, 1)]
    [InlineData(51, 50, 2)]
    [InlineData(350, 50, 7)]
    public void TotalBatches_CalculatesExpectedBatchCount(
        int trackCount,
        int batchSize,
        int expectedBatches)
    {
        var job = new DownloadJob
        {
            BatchSize = batchSize,
            Tracks = Enumerable.Range(1, trackCount)
                .Select(i => new DownloadTrackItem { Id = i.ToString() })
                .ToList()
        };

        Assert.Equal(expectedBatches, job.TotalBatches);
    }

    [Fact]
    public void EstimatedRemainingSeconds_IncludesFutureBatchPauses_AndZeroWhenCompleted()
    {
        var job = new DownloadJob
        {
            BatchSize = 50,
            PauseSecondsBetweenBatches = 15,
            CurrentBatch = 1,
            Status = JobStatus.Processing,
            Tracks = Enumerable.Range(1, 101)
                .Select(i => new DownloadTrackItem { Id = i.ToString(), Status = TrackDownloadStatus.Pending })
                .ToList()
        };

        // 101 canciones * 10s + 2 pausas futuras * 15s = 1040s
        Assert.Equal(1040, job.EstimatedRemainingSeconds);

        job.Status = JobStatus.Completed;
        Assert.Equal(0, job.EstimatedRemainingSeconds);
    }

    [Fact]
    public void TouchPoll_UpdatesLastPolledAtUtc()
    {
        DateTime oldTimestamp = DateTime.UtcNow.AddMinutes(-10);
        var job = new DownloadJob
        {
            LastPolledAtUtc = oldTimestamp
        };

        job.TouchPoll();

        Assert.True(job.LastPolledAtUtc > oldTimestamp);
    }
}
