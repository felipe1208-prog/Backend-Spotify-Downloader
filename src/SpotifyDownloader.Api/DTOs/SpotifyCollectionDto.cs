namespace SpotifyDownloader.Api.DTOs;

public class SpotifyCollectionDto
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string? CoverUrl { get; set; }
    public bool IsTruncated { get; set; }
    public List<SpotifyTrackDto> Tracks { get; set; } = [];
}
