using SpotifyDownloader.Api.Utils;

namespace SpotifyDownloader.Api.Tests;

public class SpotifyUrlParserTests
{
    [Fact]
    public void ExtractUrl_ReturnsFirstHttpUrl_WhenTextContainsExtraWords()
    {
        string raw = "Escucha esta lista https://open.spotify.com/playlist/0yGGDHrVTc4TWOLxMNTHhC?si=123 en Spotify";

        string extracted = SpotifyUrlParser.ExtractUrl(raw);

        Assert.Equal("https://open.spotify.com/playlist/0yGGDHrVTc4TWOLxMNTHhC?si=123", extracted);
    }

    [Theory]
    [InlineData("https://open.spotify.com/track/4cOdK2wGLETKBW3PvgPWqT", "track", "4cOdK2wGLETKBW3PvgPWqT")]
    [InlineData("https://open.spotify.com/playlist/1po70NcPzcjBnPxIyuKO40?si=abc", "playlist", "1po70NcPzcjBnPxIyuKO40")]
    [InlineData("https://open.spotify.com/intl-es/playlist/0yGGDHrVTc4TWOLxMNTHhC", "playlist", "0yGGDHrVTc4TWOLxMNTHhC")]
    [InlineData("https://open.spotify.com/user/felipe/playlist/0yGGDHrVTc4TWOLxMNTHhC", "playlist", "0yGGDHrVTc4TWOLxMNTHhC")]
    [InlineData("https://open.spotify.com/album/4aawyAB9vmqN3uQ7FjRGTy", "album", "4aawyAB9vmqN3uQ7FjRGTy")]
    public void Parse_ReturnsExpectedResource_ForSupportedSpotifyUrls(
        string url,
        string expectedType,
        string expectedId)
    {
        ParsedSpotifyResource? result = SpotifyUrlParser.Parse(url);

        Assert.NotNull(result);
        Assert.Equal(expectedType, result.Type);
        Assert.Equal(expectedId, result.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no es una url")]
    [InlineData("https://example.com/playlist/12345")]
    [InlineData("https://open.spotify.com/artist/12345")]
    public void Parse_ReturnsNull_ForInvalidOrUnsupportedUrls(string url)
    {
        ParsedSpotifyResource? result = SpotifyUrlParser.Parse(url);

        Assert.Null(result);
    }

    [Theory]
    [InlineData("https://spotify.link/abc123", true)]
    [InlineData("https://spoti.fi/xyz789", true)]
    [InlineData("https://open.spotify.com/track/123", false)]
    public void IsShortLink_DetectsShortSpotifyDomains(string url, bool expected)
    {
        Assert.Equal(expected, SpotifyUrlParser.IsShortLink(url));
    }
}
