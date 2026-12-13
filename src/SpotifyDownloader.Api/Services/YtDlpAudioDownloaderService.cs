using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SpotifyDownloader.Api.Models;
using SpotifyDownloader.Api.Options;
using SpotifyDownloader.Api.Services.Interfaces;
using SpotifyDownloader.Api.Utils;

namespace SpotifyDownloader.Api.Services;

public class YtDlpAudioDownloaderService : IAudioDownloaderService
{
    private static readonly Regex DownloadPercentRegex = new(
        @"\[download\]\s+(\d+(?:\.\d+)?)%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly DownloaderOptions _options;
    private readonly ILogger<YtDlpAudioDownloaderService> _logger;
    private ToolsHealthStatus? _cachedToolsHealth;
    private string? _cachedCookiesPath;

    public YtDlpAudioDownloaderService(
        IOptions<DownloaderOptions> options,
        ILogger<YtDlpAudioDownloaderService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public ToolsHealthStatus CheckToolsAvailability()
    {
        if (_cachedToolsHealth is { YtDlpAvailable: true, FfmpegAvailable: true, DenoAvailable: true })
        {
            return _cachedToolsHealth;
        }

        bool ytDlpOk = CanExecuteTool(_options.YtDlpPath, "--version");
        bool ffmpegOk = CanExecuteTool(_options.FfmpegPath, "-version");
        bool denoOk = CanExecuteTool(_options.DenoPath, "--version");
        bool cookiesConfigured = !string.IsNullOrWhiteSpace(_options.YoutubeCookiesBase64);
        var status = new ToolsHealthStatus(ytDlpOk, ffmpegOk, denoOk, cookiesConfigured);

        if (status.YtDlpAvailable)
        {
            _cachedToolsHealth = status;
        }

        return status;
    }

    public async Task<AudioDownloadResult> DownloadTrackAsync(
        DownloadTrackItem track,
        string destinationDirectory,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(destinationDirectory);

        ToolsHealthStatus tools = CheckToolsAvailability();
        if (!tools.YtDlpAvailable)
        {
            throw new InvalidOperationException(
                "No encontramos la herramienta yt-dlp en el servidor para descargar el audio.");
        }

        string safeBaseName = FileNameSanitizer.Sanitize(
            $"{track.Artist} - {track.Title}",
            track.Id);

        string safeId = FileNameSanitizer.Sanitize(track.Id, Guid.NewGuid().ToString("N"));
        string filePrefix = $"{safeId}_";
        string outputTemplate = Path.Combine(destinationDirectory, $"{filePrefix}{safeBaseName}.%(ext)s");
        string cleanQuery = $"{track.Artist} - {track.Title}";

        string? cookiesPath = ResolveCookiesFilePath();

        var attempts = new List<(string Name, string Query, string? ExtractorArgs, bool IsYouTube)>
        {
            ("YouTube móvil/VR", $"ytsearch1:{cleanQuery} audio", "youtube:player_client=android_vr,ios", true),
            ("YouTube estándar", $"ytsearch1:{cleanQuery} audio", null, true),
            ("YouTube TV", $"ytsearch1:{cleanQuery} audio", "youtube:player_client=tv_embedded,mweb", true),
            ("SoundCloud", $"scsearch1:{cleanQuery}", null, false)
        };

        string lastError = string.Empty;

        for (int attemptIndex = 0; attemptIndex < attempts.Count; attemptIndex++)
        {
            (string attemptName, string searchQuery, string? extractorArgs, bool isYouTubeAttempt) = attempts[attemptIndex];
            cancellationToken.ThrowIfCancellationRequested();
            CleanupPartialFiles(destinationDirectory, filePrefix);

            track.ProgressPercent = 8;
            track.StageText = attemptIndex == 0
                ? "Buscando audio..."
                : $"Probando respaldo ({attemptName})...";

            (bool success, string error) = await RunYtDlpAttemptAsync(
                track,
                searchQuery,
                outputTemplate,
                extractorArgs,
                isYouTubeAttempt,
                cookiesPath,
                tools,
                cancellationToken);

            if (success)
            {
                string? generatedFile = Directory
                    .GetFiles(destinationDirectory, $"{filePrefix}*")
                    .FirstOrDefault(f => !f.EndsWith(".part", StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrEmpty(generatedFile) && File.Exists(generatedFile))
                {
                    string extension = Path.GetExtension(generatedFile).ToLowerInvariant();
                    string finalFileName = $"{safeBaseName}{extension}";
                    string contentType = ResolveContentType(extension);
                    return new AudioDownloadResult(generatedFile, finalFileName, contentType);
                }
            }

            lastError = error;
            _logger.LogWarning(
                "Intento ({Attempt}) falló para {Title}: {Error}",
                attemptName,
                track.Title,
                lastError);
        }

        if (lastError.Contains("Sign in to confirm", StringComparison.OrdinalIgnoreCase) ||
            lastError.Contains("not a bot", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"YouTube pidió verificación anti-bot para \"{track.Title}\".");
        }

        throw new InvalidOperationException($"No pudimos descargar \"{track.Title}\".");
    }

    public static bool TryParseDownloadPercent(string? line, out double percent)
    {
        percent = 0;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        Match match = DownloadPercentRegex.Match(line);
        if (!match.Success)
        {
            return false;
        }

        return double.TryParse(
            match.Groups[1].Value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out percent);
    }

    private async Task<(bool Success, string Error)> RunYtDlpAttemptAsync(
        DownloadTrackItem track,
        string searchQuery,
        string outputTemplate,
        string? extractorArgs,
        bool isYouTubeAttempt,
        string? cookiesPath,
        ToolsHealthStatus tools,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = _options.YtDlpPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add("-4");
        startInfo.ArgumentList.Add("--no-playlist");
        startInfo.ArgumentList.Add("--no-warnings");
        startInfo.ArgumentList.Add("--newline");
        startInfo.ArgumentList.Add("--retries");
        startInfo.ArgumentList.Add("2");
        startInfo.ArgumentList.Add("--fragment-retries");
        startInfo.ArgumentList.Add("2");
        startInfo.ArgumentList.Add("--socket-timeout");
        startInfo.ArgumentList.Add("20");
        startInfo.ArgumentList.Add("--match-filter");
        startInfo.ArgumentList.Add("duration < 900");

        if (tools.DenoAvailable)
        {
            startInfo.ArgumentList.Add("--js-runtimes");
            startInfo.ArgumentList.Add("deno");
            startInfo.ArgumentList.Add("--remote-components");
            startInfo.ArgumentList.Add("ejs:github");
        }

        if (isYouTubeAttempt && !string.IsNullOrEmpty(cookiesPath))
        {
            startInfo.ArgumentList.Add("--cookies");
            startInfo.ArgumentList.Add(cookiesPath);
        }

        if (!string.IsNullOrWhiteSpace(extractorArgs))
        {
            startInfo.ArgumentList.Add("--extractor-args");
            startInfo.ArgumentList.Add(extractorArgs);
        }

        if (tools.FfmpegAvailable)
        {
            startInfo.ArgumentList.Add("-x");
            startInfo.ArgumentList.Add("--audio-format");
            startInfo.ArgumentList.Add("mp3");
            startInfo.ArgumentList.Add("--audio-quality");
            startInfo.ArgumentList.Add("192K");
        }
        else
        {
            startInfo.ArgumentList.Add("-f");
            startInfo.ArgumentList.Add("bestaudio[ext=m4a]/bestaudio");
        }

        startInfo.ArgumentList.Add("-o");
        startInfo.ArgumentList.Add(outputTemplate);
        startInfo.ArgumentList.Add(searchQuery);

        using var process = new Process { StartInfo = startInfo };
        process.Start();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(120));

        Task stdOutTask = ReadOutputWithProgressAsync(process.StandardOutput, track, timeoutCts.Token);
        Task<string> stdErrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
            await stdOutTask;
            string stdErr = await stdErrTask;
            return (process.ExitCode == 0, stdErr);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return (false, "Tiempo agotado descargando la canción.");
        }
    }

    private static async Task ReadOutputWithProgressAsync(
        StreamReader reader,
        DownloadTrackItem track,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(cancellationToken);
            if (line is null)
            {
                break;
            }

            if (TryParseDownloadPercent(line, out double pct))
            {
                track.ProgressPercent = Math.Clamp(15 + (int)Math.Round(pct * 0.63), 15, 78);
                track.StageText = "Descargando audio...";
            }
            else if (line.Contains("[ExtractAudio]", StringComparison.OrdinalIgnoreCase) ||
                     line.Contains("[ffmpeg]", StringComparison.OrdinalIgnoreCase))
            {
                track.ProgressPercent = 85;
                track.StageText = "Convirtiendo a MP3...";
            }
        }
    }

    private static void CleanupPartialFiles(string destinationDirectory, string filePrefix)
    {
        if (!Directory.Exists(destinationDirectory))
        {
            return;
        }

        foreach (string file in Directory.GetFiles(destinationDirectory, $"{filePrefix}*"))
        {
            try
            {
                File.Delete(file);
            }
            catch
            {
                // Ignorar si el sistema operativo aún libera el archivo.
            }
        }
    }

    private bool CanExecuteTool(string executablePath, string versionArg)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = executablePath,
                    Arguments = versionArg,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            Task<string> stdOutTask = process.StandardOutput.ReadToEndAsync();
            Task<string> stdErrTask = process.StandardError.ReadToEndAsync();

            bool exited = process.WaitForExit(15000);
            if (!exited)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                _logger.LogWarning("Tiempo agotado verificando {Tool}.", executablePath);
                return false;
            }

            string err = stdErrTask.GetAwaiter().GetResult();
            _ = stdOutTask.GetAwaiter().GetResult();

            if (process.ExitCode != 0)
            {
                _logger.LogWarning("{Tool} devolvió código {Code}: {Error}", executablePath, process.ExitCode, err);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo ejecutar {Tool}.", executablePath);
            return false;
        }
    }

    private string? ResolveCookiesFilePath()
    {
        if (string.IsNullOrWhiteSpace(_options.YoutubeCookiesBase64))
        {
            return null;
        }

        if (!string.IsNullOrEmpty(_cachedCookiesPath) && File.Exists(_cachedCookiesPath))
        {
            return _cachedCookiesPath;
        }

        try
        {
            byte[] decoded = Convert.FromBase64String(_options.YoutubeCookiesBase64.Trim());
            string cookiesPath = Path.Combine(Path.GetTempPath(), "spotify-downloader-yt-cookies.txt");
            File.WriteAllBytes(cookiesPath, decoded);
            _cachedCookiesPath = cookiesPath;
            return _cachedCookiesPath;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo decodificar YoutubeCookiesBase64.");
            return null;
        }
    }

    private static string ResolveContentType(string extension)
    {
        return extension switch
        {
            ".mp3" => "audio/mpeg",
            ".m4a" => "audio/mp4",
            ".webm" => "audio/webm",
            ".ogg" or ".opus" => "audio/ogg",
            _ => "application/octet-stream"
        };
    }
}
