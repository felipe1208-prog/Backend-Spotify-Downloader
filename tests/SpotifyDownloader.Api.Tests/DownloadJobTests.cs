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
}
