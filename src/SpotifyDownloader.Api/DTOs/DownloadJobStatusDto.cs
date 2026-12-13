namespace SpotifyDownloader.Api.DTOs;

public class DownloadTrackStatusDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public string? ErrorMessage { get; set; }
}

public class DownloadJobStatusDto
{
    public Guid JobId { get; set; }
    public string FolderName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ProgressPercent { get; set; }
    public List<DownloadTrackStatusDto> Tracks { get; set; } = [];
}
