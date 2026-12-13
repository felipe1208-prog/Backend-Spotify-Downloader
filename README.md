# Backend Spotify Downloader (`Backend-Spotify-Downloader`)

[![Backend CI](https://github.com/felipe1208-prog/Backend-Spotify-Downloader/actions/workflows/ci.yml/badge.svg)](https://github.com/felipe1208-prog/Backend-Spotify-Downloader/actions/workflows/ci.yml)
[![Licencia: MIT](https://img.shields.io/badge/Licencia-MIT-green.svg)](./LICENSE)

API REST desarrollada en **ASP.NET Core 10** (`net10.0`) que impulsa a [Descargador Pendrives (`Spotify-Downloader`)](https://github.com/felipe1208-prog/Spotify-Downloader). Se encarga de analizar enlaces de Spotify (canciones, álbumes, playlists y enlaces cortos) y procesar descargas de audio en segundo plano mediante colas y trabajadores asíncronos.

---

## Características principales

- **Lectura de metadatos de Spotify**:
  - Soporte oficial mediante *Client Credentials* con paginación completa para playlists de cientos de canciones (200–500+), compatible con el formato 2026 (`items`/`item`) y formatos anteriores (`tracks`/`track`).
  - Respaldo automático mediante vista pública `embed` / `oEmbed` cuando no hay credenciales o cuando una playlist editorial restringe el acceso por API.
  - Soporte de enlaces cortos (`spotify.link`, `spoti.fi`), rutas `/user/.../playlist/...`, álbumes (`/album/`) y canciones (`/track/`).
- **Cola y trabajadores en segundo plano**:
  - `Channel<Guid>` + `BackgroundService` (`DownloadWorker`) con concurrencia controlada y soporte de cancelación inmediata por trabajo.
  - `JobCleanupWorker` para limpieza periódica y borrado progresivo de archivos temporales apenas el cliente los guarda.
- **Descarga resiliente de audio (`yt-dlp` + `ffmpeg`)**:
  - Estrategia escalonada de fuentes (YouTube estándar → YouTube cliente alternativo → respaldo SoundCloud).
  - Conversión automática a `.mp3` cuando `ffmpeg` está disponible (o entrega del mejor formato de audio directo como `.m4a`/`.webm` en caso contrario).

---

## Arquitectura

```text
src/SpotifyDownloader.Api/
├── Controllers/                 # SpotifyController, DownloadsController
├── DTOs/                        # Contratos HTTP de entrada y salida
├── Models/                      # Entidades de trabajo y estados
├── Options/                     # SpotifyOptions, DownloaderOptions
├── Services/
│   ├── Interfaces/              # Contratos de servicios
│   ├── SpotifyMetadataService.cs
│   ├── YtDlpAudioDownloaderService.cs
│   ├── InMemoryDownloadJobStore.cs
│   └── DownloadQueue.cs
├── Utils/                       # SpotifyUrlParser, FileNameSanitizer
└── Workers/                     # DownloadWorker, JobCleanupWorker

tests/SpotifyDownloader.Api.Tests/ # Pruebas unitarias xUnit
```

---

## Endpoints principales

| Método | Ruta | Descripción |
| :--- | :--- | :--- |
| `POST` | `/api/spotify/analyze` | Analiza un enlace de Spotify y devuelve portada, título y canciones |
| `POST` | `/api/downloads/jobs` | Crea un trabajo de descarga en segundo plano |
| `GET` | `/api/downloads/jobs/{jobId}` | Consulta progreso y estado individual de cada canción |
| `GET` | `/api/downloads/jobs/{jobId}/tracks/{trackId}/file` | Descarga el archivo de audio generado |
| `DELETE` | `/api/downloads/jobs/{jobId}/tracks/{trackId}/file` | Elimina el temporal tras ser guardado por el cliente |
| `POST` | `/api/downloads/jobs/{jobId}/cancel` | Cancela un trabajo de descarga en curso |
| `GET` | `/api/downloads/health` | Verifica disponibilidad de `yt-dlp` y `ffmpeg` |

---

## Requisitos previos

- [.NET 10 SDK](https://dotnet.microsoft.com/) (o superior compatible con `net10.0`)
- `yt-dlp` disponible en el `PATH` (o configurado en `Downloader:YtDlpPath`)
- `ffmpeg` disponible en el `PATH` *(opcional, recomendado para convertir a `.mp3`)*

---

## Configuración segura de credenciales (Opcional / Recomendado para +100 canciones)

Nunca guardes tus credenciales en `appsettings.json`. En desarrollo usa `dotnet user-secrets`:

```bash
cd src/SpotifyDownloader.Api
dotnet user-secrets set "Spotify:ClientId" "TU_CLIENT_ID"
dotnet user-secrets set "Spotify:ClientSecret" "TU_CLIENT_SECRET"
```

---

## Ejecución y pruebas

```bash
# Compilar la solución
dotnet build BackendSpotifyDownloader.sln

# Ejecutar pruebas unitarias
dotnet test BackendSpotifyDownloader.sln

# Iniciar la API en desarrollo (http://localhost:5050)
dotnet run --project src/SpotifyDownloader.Api/SpotifyDownloader.Api.csproj --launch-profile http
```

---

## Despliegue en la nube (Docker / Render)

El repositorio incluye [Dockerfile](./Dockerfile) (con .NET 10, `ffmpeg`, `python3` y `yt-dlp`) y [render.yaml](./render.yaml) para desplegar gratis en **Render**:

1. Crea un **Web Service** (o **Blueprint**) en Render conectando `felipe1208-prog/Backend-Spotify-Downloader` (`Docker`, plan `Free`).
2. Configura las variables de entorno en Render:
   - `Spotify__ClientId` y `Spotify__ClientSecret` (opcional, recomendado para playlists de más de 100 canciones)
   - `Downloader__MaxConcurrentTracks=1`
   - `CORS_ALLOWED_ORIGINS` (si deseas agregar más orígenes además de los incluidos en `appsettings.json`)

---

## Integración Continua (CI)

Cada `push` o `pull_request` hacia `main` ejecuta automáticamente [`.github/workflows/ci.yml`](./.github/workflows/ci.yml):
1. `dotnet restore BackendSpotifyDownloader.sln`
2. `dotnet build BackendSpotifyDownloader.sln --configuration Release --no-restore`
3. `dotnet test BackendSpotifyDownloader.sln --configuration Release --no-build --verbosity normal`

---

## Derechos de autor y licencia

Copyright © 2026 **Sócrates Felipe Ortiz Rodriguez**.  
Distribuido bajo la licencia [MIT](./LICENSE).
