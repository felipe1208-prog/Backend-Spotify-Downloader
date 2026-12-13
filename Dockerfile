# Etapa 1: Compilación de la API ASP.NET Core 10
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/SpotifyDownloader.Api/SpotifyDownloader.Api.csproj", "src/SpotifyDownloader.Api/"]
RUN dotnet restore "src/SpotifyDownloader.Api/SpotifyDownloader.Api.csproj"

COPY ["src/SpotifyDownloader.Api/", "src/SpotifyDownloader.Api/"]
RUN dotnet publish "src/SpotifyDownloader.Api/SpotifyDownloader.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Etapa 2: Imagen final ligera con ffmpeg, python3, deno y yt-dlp[default]
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=denoland/deno:bin /deno /usr/local/bin/deno

RUN apt-get update && apt-get install -y --no-install-recommends \
    ffmpeg \
    python3 \
    python3-pip \
    curl \
    ca-certificates \
    && pip3 install --no-cache-dir --break-system-packages -U "yt-dlp[default]" \
    && yt-dlp --version \
    && deno --version \
    && ffmpeg -version \
    && apt-get clean \
    && rm -rf /var/lib/apt/lists/*

ENV XDG_CACHE_HOME=/tmp/.cache

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:10000
EXPOSE 10000

ENTRYPOINT ["dotnet", "SpotifyDownloader.Api.dll"]
