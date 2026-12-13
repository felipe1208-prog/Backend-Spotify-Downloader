using System.ComponentModel.DataAnnotations;

namespace SpotifyDownloader.Api.DTOs;

public class AnalyzeLinkRequest
{
    [Required(ErrorMessage = "Por favor, envía un enlace de Spotify.")]
    public string Url { get; set; } = string.Empty;
}
