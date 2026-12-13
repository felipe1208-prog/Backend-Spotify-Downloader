namespace SpotifyDownloader.Api.DTOs;

public class DownloadTrackStatusDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ProgressPercent { get; set; }
    public string StageText { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public string? ErrorMessage { get; set; }
}

public class DownloadJobStatusDto
{
    public Guid JobId { get; set; }
    public string FolderName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ProgressPercent { get; set; }
    public int QueuePosition { get; set; }
    public int CurrentBatch { get; set; }
    public int TotalBatches { get; set; }
    public bool IsPausedBetweenBatches { get; set; }
    public int BatchPauseRemainingSeconds { get; set; }
    public int EstimatedRemainingSeconds { get; set; }
    public List<DownloadTrackStatusDto> Tracks { get; set; } = [];
}
