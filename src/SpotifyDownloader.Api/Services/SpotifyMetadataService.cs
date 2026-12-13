using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SpotifyDownloader.Api.DTOs;
using SpotifyDownloader.Api.Options;
using SpotifyDownloader.Api.Services.Interfaces;
using SpotifyDownloader.Api.Utils;

namespace SpotifyDownloader.Api.Services;

public partial class SpotifyMetadataService : ISpotifyMetadataService
{
    private readonly HttpClient _httpClient;
    private readonly SpotifyOptions _options;
    private readonly ILogger<SpotifyMetadataService> _logger;

    private string? _cachedToken;
    private DateTime _tokenExpiresAtUtc = DateTime.MinValue;

    [GeneratedRegex(@"<script id=""__NEXT_DATA__"" type=""application/json"">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex NextDataRegex();

    public SpotifyMetadataService(
        HttpClient httpClient,
        IOptions<SpotifyOptions> options,
        ILogger<SpotifyMetadataService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<SpotifyCollectionDto> AnalyzeAsync(string url, CancellationToken cancellationToken)
    {
        string resolvedUrl = SpotifyUrlParser.ExtractUrl(url);
        if (SpotifyUrlParser.IsShortLink(resolvedUrl))
        {
            resolvedUrl = await ResolveShortLinkAsync(resolvedUrl, cancellationToken);
        }

        ParsedSpotifyResource resource = SpotifyUrlParser.Parse(resolvedUrl)
            ?? throw new ArgumentException(
                "El enlace no es una canción, álbum o playlist válida de Spotify.");

        if (_options.HasCredentials)
        {
            try
            {
                SpotifyCollectionDto official = await FetchFromOfficialApiAsync(resource, cancellationToken);
                if (official.Tracks.Count > 0)
                {
                    return official;
                }

                _logger.LogWarning("API oficial devolvió 0 canciones para {Url}; usando respaldo público.", resolvedUrl);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Fallo en API oficial para {Url}; usando respaldo público.", resolvedUrl);
            }
        }

        return await FetchFromPublicEmbedAsync(resource, resolvedUrl, cancellationToken);
    }

    private async Task<string> ResolveShortLinkAsync(string shortUrl, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(shortUrl, cancellationToken);
            string? finalUrl = response.RequestMessage?.RequestUri?.ToString();
            return !string.IsNullOrWhiteSpace(finalUrl) ? finalUrl : shortUrl;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo resolver el enlace corto {Url}", shortUrl);
            return shortUrl;
        }
    }

    private async Task<SpotifyCollectionDto> FetchFromOfficialApiAsync(
        ParsedSpotifyResource resource,
        CancellationToken cancellationToken)
    {
        string token = await GetAccessTokenAsync(cancellationToken);

        return resource.Type switch
        {
            "track" => await FetchOfficialTrackAsync(resource.Id, token, cancellationToken),
            "album" => await FetchOfficialAlbumAsync(resource.Id, token, cancellationToken),
            _ => await FetchOfficialPlaylistAsync(resource.Id, token, cancellationToken)
        };
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(_cachedToken) && DateTime.UtcNow < _tokenExpiresAtUtc)
        {
            return _cachedToken;
        }

        string rawCreds = $"{_options.ClientId}:{_options.ClientSecret}";
        string encodedCreds = Convert.ToBase64String(Encoding.UTF8.GetBytes(rawCreds));

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://accounts.spotify.com/api/token");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", encodedCreds);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials"
        });

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        _cachedToken = doc.RootElement.GetProperty("access_token").GetString()!;
        int expiresIn = doc.RootElement.GetProperty("expires_in").GetInt32();
        _tokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 60));

        return _cachedToken;
    }

    private async Task<SpotifyCollectionDto> FetchOfficialTrackAsync(
        string trackId,
        string token,
        CancellationToken cancellationToken)
    {
        using JsonDocument doc = await GetSpotifyJsonAsync(
            $"https://api.spotify.com/v1/tracks/{trackId}",
            token,
            cancellationToken);

        JsonElement root = doc.RootElement;
        string title = root.GetProperty("name").GetString() ?? "Canción";
        string artists = ReadArtists(root);
        string album = root.TryGetProperty("album", out JsonElement albumEl)
            ? albumEl.GetProperty("name").GetString() ?? string.Empty
            : string.Empty;
        string? cover = ReadFirstImage(root, "album");
        int durationMs = root.TryGetProperty("duration_ms", out JsonElement durEl) ? durEl.GetInt32() : 0;

        return new SpotifyCollectionDto
        {
            Id = trackId,
            Type = "track",
            Title = title,
            Author = artists,
            CoverUrl = cover,
            Tracks =
            [
                new SpotifyTrackDto
                {
                    Id = trackId,
                    Title = title,
                    Artist = artists,
                    Album = album,
                    DurationMs = durationMs,
                    CoverUrl = cover
                }
            ]
        };
    }

    private async Task<SpotifyCollectionDto> FetchOfficialAlbumAsync(
        string albumId,
        string token,
        CancellationToken cancellationToken)
    {
        using JsonDocument doc = await GetSpotifyJsonAsync(
            $"https://api.spotify.com/v1/albums/{albumId}",
            token,
            cancellationToken);

        JsonElement root = doc.RootElement;
        string title = root.TryGetProperty("name", out JsonElement nameEl)
            ? nameEl.GetString() ?? "Álbum"
            : "Álbum";
        string artists = ReadArtists(root);
        string? cover = ReadFirstImage(root, null);

        var tracks = new List<SpotifyTrackDto>();
        if (root.TryGetProperty("tracks", out JsonElement tracksPage) &&
            tracksPage.ValueKind == JsonValueKind.Object)
        {
            AppendOfficialAlbumTracks(tracksPage, title, cover, tracks);

            string? nextUrl = tracksPage.TryGetProperty("next", out JsonElement nextEl)
                ? nextEl.GetString()
                : null;

            while (!string.IsNullOrEmpty(nextUrl))
            {
                using JsonDocument pageDoc = await GetSpotifyJsonAsync(nextUrl, token, cancellationToken);
                AppendOfficialAlbumTracks(pageDoc.RootElement, title, cover, tracks);
                nextUrl = pageDoc.RootElement.TryGetProperty("next", out JsonElement pageNext)
                    ? pageNext.GetString()
                    : null;
            }
        }

        return new SpotifyCollectionDto
        {
            Id = albumId,
            Type = "album",
            Title = title,
            Author = artists,
            CoverUrl = cover,
            Tracks = tracks
        };
    }

    private static void AppendOfficialAlbumTracks(
        JsonElement pageElement,
        string albumTitle,
        string? coverUrl,
        List<SpotifyTrackDto> target)
    {
        if (!pageElement.TryGetProperty("items", out JsonElement items))
        {
            return;
        }

        foreach (JsonElement trackEl in items.EnumerateArray())
        {
            string? id = trackEl.TryGetProperty("id", out JsonElement idEl) ? idEl.GetString() : null;
            string? name = trackEl.TryGetProperty("name", out JsonElement nameEl) ? nameEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            string trackArtists = ReadArtists(trackEl);
            int durationMs = trackEl.TryGetProperty("duration_ms", out JsonElement durEl) ? durEl.GetInt32() : 0;

            target.Add(new SpotifyTrackDto
            {
                Id = id,
                Title = name,
                Artist = trackArtists,
                Album = albumTitle,
                DurationMs = durationMs,
                CoverUrl = coverUrl
            });
        }
    }

    private async Task<SpotifyCollectionDto> FetchOfficialPlaylistAsync(
        string playlistId,
        string token,
        CancellationToken cancellationToken)
    {
        using JsonDocument doc = await GetSpotifyJsonAsync(
            $"https://api.spotify.com/v1/playlists/{playlistId}",
            token,
            cancellationToken);

        JsonElement root = doc.RootElement;
        string title = root.TryGetProperty("name", out JsonElement nameEl)
            ? nameEl.GetString() ?? "Playlist"
            : "Playlist";
        string owner = root.TryGetProperty("owner", out JsonElement ownerEl) &&
                       ownerEl.TryGetProperty("display_name", out JsonElement displayNameEl)
            ? displayNameEl.GetString() ?? "Spotify"
            : "Spotify";
        string? cover = ReadFirstImage(root, null);

        var tracks = new List<SpotifyTrackDto>();
        bool hasTracksPage =
            (root.TryGetProperty("items", out JsonElement tracksPage) && tracksPage.ValueKind == JsonValueKind.Object) ||
            (root.TryGetProperty("tracks", out tracksPage) && tracksPage.ValueKind == JsonValueKind.Object);

        if (hasTracksPage)
        {
            AppendOfficialPlaylistTracks(tracksPage, tracks);

            string? nextUrl = tracksPage.TryGetProperty("next", out JsonElement nextEl)
                ? nextEl.GetString()
                : null;

            while (!string.IsNullOrEmpty(nextUrl))
            {
                using JsonDocument pageDoc = await GetSpotifyJsonAsync(nextUrl, token, cancellationToken);
                AppendOfficialPlaylistTracks(pageDoc.RootElement, tracks);
                nextUrl = pageDoc.RootElement.TryGetProperty("next", out JsonElement pageNext)
                    ? pageNext.GetString()
                    : null;
            }
        }

        if (tracks.Count == 0)
        {
            string? nextUrl = $"https://api.spotify.com/v1/playlists/{playlistId}/items?limit=100";
            while (!string.IsNullOrEmpty(nextUrl))
            {
                using JsonDocument pageDoc = await GetSpotifyJsonAsync(nextUrl, token, cancellationToken);
                AppendOfficialPlaylistTracks(pageDoc.RootElement, tracks);
                nextUrl = pageDoc.RootElement.TryGetProperty("next", out JsonElement pageNext)
                    ? pageNext.GetString()
                    : null;
            }
        }

        return new SpotifyCollectionDto
        {
            Id = playlistId,
            Type = "playlist",
            Title = title,
            Author = owner,
            CoverUrl = cover,
            Tracks = tracks
        };
    }

    private static void AppendOfficialPlaylistTracks(JsonElement pageElement, List<SpotifyTrackDto> target)
    {
        if (!pageElement.TryGetProperty("items", out JsonElement items))
        {
            return;
        }

        foreach (JsonElement item in items.EnumerateArray())
        {
            bool hasTrack =
                (item.TryGetProperty("item", out JsonElement trackEl) && trackEl.ValueKind == JsonValueKind.Object) ||
                (item.TryGetProperty("track", out trackEl) && trackEl.ValueKind == JsonValueKind.Object);

            if (!hasTrack)
            {
                continue;
            }

            string? id = trackEl.TryGetProperty("id", out JsonElement idEl) ? idEl.GetString() : null;
            string? name = trackEl.TryGetProperty("name", out JsonElement nameEl) ? nameEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            string artists = ReadArtists(trackEl);
            string album = trackEl.TryGetProperty("album", out JsonElement albumEl) &&
                           albumEl.TryGetProperty("name", out JsonElement albumNameEl)
                ? albumNameEl.GetString() ?? string.Empty
                : string.Empty;
            string? cover = ReadFirstImage(trackEl, "album");
            int durationMs = trackEl.TryGetProperty("duration_ms", out JsonElement durEl) ? durEl.GetInt32() : 0;

            target.Add(new SpotifyTrackDto
            {
                Id = id,
                Title = name,
                Artist = artists,
                Album = album,
                DurationMs = durationMs,
                CoverUrl = cover
            });
        }
    }

    private async Task<JsonDocument> GetSpotifyJsonAsync(
        string endpoint,
        string token,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                "No pudimos encontrar esa canción o playlist en Spotify. Verifica que sea pública.");
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonDocument.Parse(body);
    }

    private async Task<SpotifyCollectionDto> FetchFromPublicEmbedAsync(
        ParsedSpotifyResource resource,
        string originalUrl,
        CancellationToken cancellationToken)
    {
        string embedUrl = $"https://open.spotify.com/embed/{resource.Type}/{resource.Id}";
        using var request = new HttpRequestMessage(HttpMethod.Get, embedUrl);
        request.Headers.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                "No pudimos acceder a ese enlace de Spotify. Revisa que sea público y esté bien copiado.");
        }

        string html = await response.Content.ReadAsStringAsync(cancellationToken);
        Match match = NextDataRegex().Match(html);

        if (match.Success)
        {
            try
            {
                return ParseNextDataEmbed(match.Groups[1].Value, resource);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo interpretar __NEXT_DATA__ para {Url}", originalUrl);
            }
        }

        if (resource.Type == "track")
        {
            return await FetchOEmbedTrackFallbackAsync(resource.Id, originalUrl, cancellationToken);
        }

        throw new InvalidOperationException(
            "No logramos leer las canciones de esta playlist pública. Si es privada, cámbiala a pública o configura credenciales de Spotify.");
    }

    private static SpotifyCollectionDto ParseNextDataEmbed(string json, ParsedSpotifyResource resource)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement entity = doc.RootElement
            .GetProperty("props")
            .GetProperty("pageProps")
            .GetProperty("state")
            .GetProperty("data")
            .GetProperty("entity");

        string title = entity.TryGetProperty("name", out JsonElement nameEl)
            ? nameEl.GetString() ?? "Música de Spotify"
            : entity.TryGetProperty("title", out JsonElement titleEl)
                ? titleEl.GetString() ?? "Música de Spotify"
                : "Música de Spotify";

        string author = entity.TryGetProperty("subtitle", out JsonElement subEl)
            ? subEl.GetString() ?? "Spotify"
            : "Spotify";

        string? coverUrl = ReadEmbedCover(entity);
        var tracks = new List<SpotifyTrackDto>();

        if (resource.Type == "track")
        {
            string artists = ReadEmbedArtists(entity, author);
            int durationMs = entity.TryGetProperty("duration", out JsonElement durEl) ? durEl.GetInt32() : 0;

            tracks.Add(new SpotifyTrackDto
            {
                Id = resource.Id,
                Title = title,
                Artist = artists,
                Album = string.Empty,
                DurationMs = durationMs,
                CoverUrl = coverUrl
            });

            author = artists;
        }
        else if (entity.TryGetProperty("trackList", out JsonElement trackList))
        {
            int index = 1;
            foreach (JsonElement item in trackList.EnumerateArray())
            {
                string trackTitle = item.TryGetProperty("title", out JsonElement tTitle)
                    ? tTitle.GetString() ?? $"Canción {index}"
                    : $"Canción {index}";

                string trackArtist = item.TryGetProperty("subtitle", out JsonElement tSub)
                    ? tSub.GetString() ?? "Artista"
                    : "Artista";

                string trackId = ExtractTrackIdFromUri(item, index);
                int durationMs = item.TryGetProperty("duration", out JsonElement tDur) ? tDur.GetInt32() : 0;

                tracks.Add(new SpotifyTrackDto
                {
                    Id = trackId,
                    Title = trackTitle,
                    Artist = trackArtist.Replace('\u00A0', ' '),
                    Album = title,
                    DurationMs = durationMs,
                    CoverUrl = coverUrl
                });

                index++;
            }
        }

        if (tracks.Count == 0)
        {
            throw new InvalidOperationException("No se encontraron canciones en este enlace.");
        }

        return new SpotifyCollectionDto
        {
            Id = resource.Id,
            Type = resource.Type,
            Title = title,
            Author = author.Replace('\u00A0', ' '),
            CoverUrl = coverUrl,
            IsTruncated = resource.Type == "playlist" && tracks.Count >= 100,
            Tracks = tracks
        };
    }

    private async Task<SpotifyCollectionDto> FetchOEmbedTrackFallbackAsync(
        string trackId,
        string originalUrl,
        CancellationToken cancellationToken)
    {
        string endpoint = $"https://open.spotify.com/oembed?url={Uri.EscapeDataString(originalUrl)}";
        using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, cancellationToken);
        response.EnsureSuccessStatusCode();

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        JsonElement root = doc.RootElement;

        string title = root.TryGetProperty("title", out JsonElement titleEl)
            ? titleEl.GetString() ?? "Canción de Spotify"
            : "Canción de Spotify";
        string? cover = root.TryGetProperty("thumbnail_url", out JsonElement thumbEl)
            ? thumbEl.GetString()
            : null;

        return new SpotifyCollectionDto
        {
            Id = trackId,
            Type = "track",
            Title = title,
            Author = "Spotify",
            CoverUrl = cover,
            Tracks =
            [
                new SpotifyTrackDto
                {
                    Id = trackId,
                    Title = title,
                    Artist = "Spotify",
                    Album = string.Empty,
                    DurationMs = 0,
                    CoverUrl = cover
                }
            ]
        };
    }

    private static string ExtractTrackIdFromUri(JsonElement item, int fallbackIndex)
    {
        if (item.TryGetProperty("uri", out JsonElement uriEl))
        {
            string? uri = uriEl.GetString();
            if (!string.IsNullOrWhiteSpace(uri))
            {
                string[] parts = uri.Split(':');
                if (parts.Length > 0)
                {
                    return parts[^1];
                }
            }
        }

        if (item.TryGetProperty("uid", out JsonElement uidEl) && !string.IsNullOrWhiteSpace(uidEl.GetString()))
        {
            return uidEl.GetString()!;
        }

        return $"track-{fallbackIndex}";
    }

    private static string ReadArtists(JsonElement trackElement)
    {
        if (!trackElement.TryGetProperty("artists", out JsonElement artistsEl))
        {
            return "Artista";
        }

        var names = new List<string>();
        foreach (JsonElement artist in artistsEl.EnumerateArray())
        {
            string? name = artist.TryGetProperty("name", out JsonElement n) ? n.GetString() : null;
            if (!string.IsNullOrWhiteSpace(name))
            {
                names.Add(name);
            }
        }

        return names.Count > 0 ? string.Join(", ", names) : "Artista";
    }

    private static string ReadEmbedArtists(JsonElement entity, string fallback)
    {
        if (!entity.TryGetProperty("artists", out JsonElement artistsEl))
        {
            return fallback;
        }

        var names = new List<string>();
        foreach (JsonElement artist in artistsEl.EnumerateArray())
        {
            string? name = artist.TryGetProperty("name", out JsonElement n) ? n.GetString() : null;
            if (!string.IsNullOrWhiteSpace(name))
            {
                names.Add(name);
            }
        }

        return names.Count > 0 ? string.Join(", ", names) : fallback;
    }

    private static string? ReadFirstImage(JsonElement root, string? nestedObjectName)
    {
        JsonElement container = root;
        if (!string.IsNullOrEmpty(nestedObjectName) &&
            !root.TryGetProperty(nestedObjectName, out container))
        {
            return null;
        }

        if (!container.TryGetProperty("images", out JsonElement images) ||
            images.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement img in images.EnumerateArray())
        {
            if (img.TryGetProperty("url", out JsonElement urlEl))
            {
                return urlEl.GetString();
            }
        }

        return null;
    }

    private static string? ReadEmbedCover(JsonElement entity)
    {
        if (entity.TryGetProperty("coverArt", out JsonElement coverArt) &&
            coverArt.TryGetProperty("sources", out JsonElement sources))
        {
            foreach (JsonElement source in sources.EnumerateArray())
            {
                if (source.TryGetProperty("url", out JsonElement urlEl))
                {
                    return urlEl.GetString();
                }
            }
        }

        if (entity.TryGetProperty("visualIdentity", out JsonElement visual) &&
            visual.TryGetProperty("image", out JsonElement images))
        {
            foreach (JsonElement image in images.EnumerateArray())
            {
                if (image.TryGetProperty("url", out JsonElement urlEl))
                {
                    return urlEl.GetString();
                }
            }
        }

        return null;
    }
}
