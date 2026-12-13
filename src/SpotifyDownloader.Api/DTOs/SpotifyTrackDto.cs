namespace SpotifyDownloader.Api.DTOs;

public class SpotifyTrackDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public int DurationMs { get; set; }
    public string? CoverUrl { get; set; }
}
