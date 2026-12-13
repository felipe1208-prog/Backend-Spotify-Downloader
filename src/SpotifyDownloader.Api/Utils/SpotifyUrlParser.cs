using System.Text.RegularExpressions;

namespace SpotifyDownloader.Api.Utils;

public record ParsedSpotifyResource(string Type, string Id);

public static partial class SpotifyUrlParser
{
    [GeneratedRegex(@"^/(?:intl-[a-z-]+/)?(?:user/[^/]+/)?(track|playlist|album)/([a-zA-Z0-9]+)", RegexOptions.IgnoreCase)]
    private static partial Regex PathPattern();

    [GeneratedRegex(@"https?://[^\s]+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlExtractPattern();

    public static string ExtractUrl(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return string.Empty;
        }

        Match match = UrlExtractPattern().Match(rawInput.Trim());
        return match.Success ? match.Value : rawInput.Trim();
    }

    public static bool IsShortLink(string? rawUrl)
    {
        string extracted = ExtractUrl(rawUrl);
        if (!Uri.TryCreate(extracted, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        return uri.Host.Equals("spotify.link", StringComparison.OrdinalIgnoreCase) ||
               uri.Host.Equals("spoti.fi", StringComparison.OrdinalIgnoreCase);
    }

    public static ParsedSpotifyResource? Parse(string? rawUrl)
    {
        string extracted = ExtractUrl(rawUrl);
        if (string.IsNullOrWhiteSpace(extracted))
        {
            return null;
        }

        if (!Uri.TryCreate(extracted, UriKind.Absolute, out Uri? uri))
        {
            return null;
        }

        bool validHost =
            uri.Host.Equals("open.spotify.com", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.Equals("play.spotify.com", StringComparison.OrdinalIgnoreCase);

        if (!validHost)
        {
            return null;
        }

        Match match = PathPattern().Match(uri.AbsolutePath);
        if (!match.Success)
        {
            return null;
        }

        string type = match.Groups[1].Value.ToLowerInvariant();
        string id = match.Groups[2].Value;
        return new ParsedSpotifyResource(type, id);
    }
}
