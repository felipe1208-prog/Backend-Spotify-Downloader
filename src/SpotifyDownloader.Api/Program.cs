using SpotifyDownloader.Api.Options;
using SpotifyDownloader.Api.Services;
using SpotifyDownloader.Api.Services.Interfaces;
using SpotifyDownloader.Api.Workers;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string? portEnv = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(portEnv))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{portEnv}");
}

builder.Services.Configure<SpotifyOptions>(
    builder.Configuration.GetSection(SpotifyOptions.SectionName));
builder.Services.Configure<DownloaderOptions>(
    builder.Configuration.GetSection(DownloaderOptions.SectionName));

string[] configuredOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:5173", "http://localhost:4173"];

string? extraOriginsEnv = Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS");
string[] extraOrigins = string.IsNullOrWhiteSpace(extraOriginsEnv)
    ? []
    : extraOriginsEnv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

string[] allowedOrigins = configuredOrigins
    .Concat(extraOrigins)
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Content-Disposition");
    });
});

builder.Services.AddControllers();
builder.Services.AddHttpClient<ISpotifyMetadataService, SpotifyMetadataService>();

builder.Services.AddSingleton<IDownloadJobStore, InMemoryDownloadJobStore>();
builder.Services.AddSingleton<IDownloadQueue, DownloadQueue>();
builder.Services.AddSingleton<IAudioDownloaderService, YtDlpAudioDownloaderService>();

builder.Services.AddHostedService<DownloadWorker>();
builder.Services.AddHostedService<JobCleanupWorker>();

WebApplication app = builder.Build();

app.UseCors("FrontendPolicy");
app.MapGet("/", () => Results.Ok(new { service = "Backend-Spotify-Downloader", status = "ok" }));
app.MapControllers();

app.Run();
