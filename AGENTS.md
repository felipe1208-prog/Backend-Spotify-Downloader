# Guía para Agentes — Backend ASP.NET Core 10 (`Backend-Spotify-Downloader`)

Antes de editar o añadir código, lee [RULES.md](./RULES.md).

---

## 1. Estructura del Repositorio

```text
Backend-Spotify-Downloader/
├── BackendSpotifyDownloader.sln
├── RULES.md
├── AGENTS.md
└── src/
    └── SpotifyDownloader.Api/
        ├── Controllers/
        │   ├── SpotifyController.cs        # Analiza enlaces de Spotify (track / playlist)
        │   └── DownloadsController.cs      # Crea jobs, consulta progreso y entrega archivos
        ├── DTOs/                           # Contratos de entrada/salida HTTP
        ├── Models/                         # Entidades internas de jobs y canciones
        ├── Options/                        # Configuración fuertemente tipada (Spotify, Downloader)
        ├── Services/
        │   ├── Interfaces/                 # Contratos de servicios
        │   ├── SpotifyMetadataService.cs   # API oficial + respaldo embed/oEmbed
        │   ├── YtDlpAudioDownloaderService.cs # Ejecución segura de yt-dlp / ffmpeg
        │   ├── InMemoryDownloadJobStore.cs # Almacén thread-safe de jobs
        │   └── DownloadQueue.cs            # Cola basada en Channel<Guid>
        ├── Utils/
        │   ├── SpotifyUrlParser.cs         # Parser de URLs de Spotify
        │   └── FileNameSanitizer.cs        # Limpieza segura de nombres de archivo
        ├── Workers/
        │   ├── DownloadWorker.cs           # Procesa descargas en segundo plano
        │   └── JobCleanupWorker.cs         # Limpia carpetas temporales vencidas
        ├── appsettings.json
        └── Program.cs
```

---

## 2. Frontend Asociado

Consume esta API desde `C:\Users\HP\Documents\Proyectos\Spotify-Downloader` (puerto por defecto del backend: `http://localhost:5050`).

---

## 3. Comandos Útiles (.NET CLI)

- Compilar: `dotnet build src/SpotifyDownloader.Api/SpotifyDownloader.Api.csproj`
- Ejecutar en desarrollo: `dotnet run --project src/SpotifyDownloader.Api/SpotifyDownloader.Api.csproj`

---

## 4. Checklist antes de Terminar Cambios

1. ¿Los endpoints devuelven DTOs y mensajes de error claros en español?
2. ¿Se mantuvo la arquitectura de nivel medio (Controllers -> Services -> Workers)?
3. ¿Se validaron y sanitizaron nombres de archivos y rutas temporales?
4. ¿`dotnet build` compila con 0 errores?
