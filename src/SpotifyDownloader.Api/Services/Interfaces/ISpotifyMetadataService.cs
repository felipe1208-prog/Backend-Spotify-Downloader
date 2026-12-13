using SpotifyDownloader.Api.DTOs;

namespace SpotifyDownloader.Api.Services.Interfaces;

public interface ISpotifyMetadataService
{
    Task<SpotifyCollectionDto> AnalyzeAsync(string url, CancellationToken cancellationToken);
}
