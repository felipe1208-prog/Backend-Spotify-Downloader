# Reglas del Proyecto — Backend ASP.NET Core 10 (`Backend-Spotify-Downloader`)

Este documento establece las reglas obligatorias de arquitectura, nivel de código y diseño de API para el backend de Spotify Downloader. Todo agente o desarrollador humano debe respetarlas.

---

## 1. Stack Tecnológico Obligatorio

- **Framework**: ASP.NET Core 10 (`net10.0`, C#).
- **Arquitectura**: Web API con controladores (`Controllers/`), servicios con interfaces (`Services/`), trabajadores en segundo plano (`Workers/`), objetos de transferencia (`DTOs/`), modelos de dominio (`Models/`), configuración tipada (`Options/`) y utilidades (`Utils/`).
- **Cola en segundo plano**: `System.Threading.Channels.Channel<Guid>` + `BackgroundService`.
- **Descarga de audio**: Proceso externo `yt-dlp` (y conversión automática a `.mp3` mediante `ffmpeg` cuando esté instalado en el sistema).

---

## 2. Nivel de Código y Buenas Prácticas

- **Nivel de código MEDIO**: Prohibido introducir sobre-ingeniería (CQRS innecesario, MediatR, reflection avanzada, expresiones dinámicas complejas o patrones difíciles de leer para un equipo humano).
- Código claro, explícito, bien nombrado y fácil de depurar.
- **Separación de capas estricta**:
  - Los `Controllers` solo validan entrada, llaman a servicios/tiendas y devuelven DTOs con códigos HTTP adecuados.
  - La lógica de negocio vive en `Services/`.
  - Los `Workers/` solo orquestan trabajos en segundo plano y limpieza de archivos temporales.
  - Nunca exponer modelos internos directamente en la respuesta HTTP; usar `DTOs/` siempre.
- Manejo de errores amigable: devolver mensajes claros en español en el cuerpo JSON (`{ message: "..." }`) cuando un enlace sea inválido o falle una descarga.

---

## 3. Reglas de Seguridad y CORS

- Nunca exponer secretos (`Spotify:ClientId`, `Spotify:ClientSecret`) en respuestas ni en el repositorio.
- Mantener CORS configurado para el frontend PWA (`http://localhost:5173` y `http://localhost:4173`) exponiendo el encabezado `Content-Disposition` para que el navegador pueda leer el nombre de cada archivo descargado.
- Sanitizar siempre los nombres de archivos y carpetas antes de crear rutas en disco (`Utils/FileNameSanitizer.cs`).
