using System.ComponentModel.DataAnnotations;

namespace SpotifyDownloader.Api.DTOs;

public class CreateDownloadJobRequest
{
    [Required(ErrorMessage = "El nombre de la carpeta es obligatorio.")]
    public string FolderName { get; set; } = string.Empty;

    [MinLength(1, ErrorMessage = "Debes elegir al menos una canción para descargar.")]
    public List<SpotifyTrackDto> Tracks { get; set; } = [];
}
