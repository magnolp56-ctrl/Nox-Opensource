using Nox.Contracts.Sdk;

namespace Nox.Core;

/// <summary>
/// Internes Nox-Dateizuordnungssystem — vollständig getrennt von systemweiten
/// Windows-Standardanwendungen (keine Registry-Hacks).
/// </summary>
public static class NoxFileAssociationRegistry
{
    public static List<NoxFileAssociation> CreateDefaults() =>
    [
        new(".txt", "notes", "Textdateien"),
        new(".md", "notes", "Markdown-Notizen"),
        new(".json", "notes", "JSON-Konfiguration"),
        new(".log", "notes", "Protokolldateien"),
        new(".cs", "notes", "C#-Quelltext"),
        new(".xaml", "notes", "XAML-Dateien"),
        new(".ps1", "notes", "PowerShell-Skripte"),
        new(".png", "gallery", "PNG-Bilder"),
        new(".jpg", "gallery", "JPEG-Bilder"),
        new(".jpeg", "gallery", "JPEG-Bilder"),
        new(".webp", "gallery", "WebP-Bilder"),
        new(".bmp", "gallery", "Bitmap-Bilder"),
        new("folder", "explorer", "Ordner & Laufwerke"),
        new("http", "browser", "HTTP-Links"),
        new("https", "browser", "HTTPS-Links")
    ];

    public static string? ResolveAppForPath(string path, IReadOnlyList<NoxFileAssociation>? overrides = null)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (Directory.Exists(path)) return "explorer";
        string ext = Path.GetExtension(path);
        return ResolveAppForExtension(ext, overrides);
    }

    public static string? ResolveAppForExtension(string ext, IReadOnlyList<NoxFileAssociation>? overrides = null)
    {
        if (string.IsNullOrWhiteSpace(ext)) return null;
        string normalized = ext.StartsWith('.') ? ext.ToLowerInvariant() : "." + ext.ToLowerInvariant();
        IEnumerable<NoxFileAssociation> list = overrides is { Count: > 0 } ? overrides : CreateDefaults();
        return list.FirstOrDefault(a => a.Enabled && string.Equals(a.Pattern, normalized, StringComparison.OrdinalIgnoreCase))?.TargetAppId;
    }

    public static IReadOnlyList<string> AvailableTargetAppIds { get; } =
    [
        "notes", "gallery", "explorer", "browser", "terminal", "diagnostics"
    ];
}
