# Etapa 1: Compilación de la API ASP.NET Core 10
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/SpotifyDownloader.Api/SpotifyDownloader.Api.csproj", "src/SpotifyDownloader.Api/"]
RUN dotnet restore "src/SpotifyDownloader.Api/SpotifyDownloader.Api.csproj"

COPY ["src/SpotifyDownloader.Api/", "src/SpotifyDownloader.Api/"]
RUN dotnet publish "src/SpotifyDownloader.Api/SpotifyDownloader.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Etapa 2: Imagen final ligera con ffmpeg, python3 y yt-dlp
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends \
    ffmpeg \
    python3 \
    curl \
    ca-certificates \
    && curl -L https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp -o /usr/local/bin/yt-dlp \
    && chmod a+rx /usr/local/bin/yt-dlp \
    && yt-dlp --version \
    && ffmpeg -version \
    && apt-get clean \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:10000
EXPOSE 10000

ENTRYPOINT ["dotnet", "SpotifyDownloader.Api.dll"]
