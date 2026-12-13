using Microsoft.AspNetCore.Mvc;
using SpotifyDownloader.Api.DTOs;
using SpotifyDownloader.Api.Services.Interfaces;

namespace SpotifyDownloader.Api.Controllers;

[ApiController]
[Route("api/spotify")]
public class SpotifyController : ControllerBase
{
    private readonly ISpotifyMetadataService _metadataService;
    private readonly ILogger<SpotifyController> _logger;

    public SpotifyController(
        ISpotifyMetadataService metadataService,
        ILogger<SpotifyController> logger)
    {
        _metadataService = metadataService;
        _logger = logger;
    }

    [HttpPost("analyze")]
    public async Task<ActionResult<SpotifyCollectionDto>> Analyze(
        [FromBody] AnalyzeLinkRequest request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Analizando enlace de Spotify: {Url}", request.Url);

        try
        {
            SpotifyCollectionDto result = await _metadataService.AnalyzeAsync(
                request.Url,
                cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado analizando el enlace de Spotify.");
            return StatusCode(500, new { message = "Ocurrió un error al consultar Spotify. Inténtalo nuevamente." });
        }
    }
}
