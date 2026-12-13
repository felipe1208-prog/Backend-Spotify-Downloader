using SpotifyDownloader.Api.Utils;

namespace SpotifyDownloader.Api.Tests;

public class FileNameSanitizerTests
{
    [Fact]
    public void Sanitize_RemovesInvalidFileNameCharacters()
    {
        string result = FileNameSanitizer.Sanitize("Rock: 90s / Mix* <2026>?");

        Assert.Equal("Rock 90s Mix 2026", result);
    }

    [Fact]
    public void Sanitize_ReturnsFallback_WhenValueIsBlank()
    {
        Assert.Equal("Mi Carpeta", FileNameSanitizer.Sanitize("   ", "Mi Carpeta"));
        Assert.Equal("archivo", FileNameSanitizer.Sanitize(null));
    }

    [Fact]
    public void Sanitize_TruncatesLongNamesTo120Characters()
    {
        string longName = new string('a', 150);

        string result = FileNameSanitizer.Sanitize(longName);

        Assert.Equal(120, result.Length);
    }
}
