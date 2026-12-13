using SpotifyDownloader.Api.Options;
using SpotifyDownloader.Api.Services;
using SpotifyDownloader.Api.Services.Interfaces;
using SpotifyDownloader.Api.Workers;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<SpotifyOptions>(
    builder.Configuration.GetSection(SpotifyOptions.SectionName));
builder.Services.Configure<DownloaderOptions>(
    builder.Configuration.GetSection(DownloaderOptions.SectionName));

string[] allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:5173", "http://localhost:4173"];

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
app.MapControllers();

app.Run();
