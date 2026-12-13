namespace SpotifyDownloader.Api.Utils;

public static class FileNameSanitizer
{
    private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars()
        .Concat(['\\', '/', ':', '*', '?', '"', '<', '>', '|'])
        .Distinct()
        .ToArray();

    public static string Sanitize(string? value, string fallback = "archivo")
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        string cleaned = value.Trim();
        foreach (char invalid in InvalidChars)
        {
            cleaned = cleaned.Replace(invalid, ' ');
        }

        cleaned = string.Join(' ', cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (cleaned.Length > 120)
        {
            cleaned = cleaned[..120].Trim();
        }

        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }
}
