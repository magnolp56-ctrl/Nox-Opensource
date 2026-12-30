namespace Nox.Security;

/// <summary>
/// Verhindert Path Traversal und unzulässige Dateizugriffe außerhalb freigegebener Stammverzeichnisse.
/// </summary>
public static class PathGuard
{
    public static bool TryResolveSafePath(string allowedRoot, string relativeOrCandidatePath, out string resolvedFullPath, out string error)
    {
        resolvedFullPath = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(allowedRoot) || string.IsNullOrWhiteSpace(relativeOrCandidatePath))
        {
            error = "Pfad oder Stammverzeichnis darf nicht leer sein.";
            return false;
        }

        if (relativeOrCandidatePath.Contains('\0'))
        {
            error = "Ungültiges Null-Byte im Pfad erkannt.";
            return false;
        }

        try
        {
            string normalizedRoot = Path.GetFullPath(allowedRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string combined = Path.IsPathRooted(relativeOrCandidatePath)
                ? relativeOrCandidatePath
                : Path.Combine(normalizedRoot, relativeOrCandidatePath);

            string candidateFull = Path.GetFullPath(combined);
            string rootWithSep = normalizedRoot + Path.DirectorySeparatorChar;

            bool isSame = string.Equals(candidateFull, normalizedRoot, StringComparison.OrdinalIgnoreCase);
            bool isChild = candidateFull.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase);

            if (!isSame && !isChild)
            {
                error = "Pfadzugriff außerhalb des erlaubten Verzeichnisses wurde blockiert.";
                return false;
            }

            if (ContainsReparsePoint(normalizedRoot, candidateFull))
            {
                error = "Symlink/Junction/Reparse Point innerhalb des Pfads wurde blockiert.";
                return false;
            }

            resolvedFullPath = candidateFull;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = "Ungültiges Pfadformat.";
            return false;
        }
    }

    public static bool ContainsReparsePoint(string allowedRoot, string candidateFull)
    {
        string normalizedRoot = Path.GetFullPath(allowedRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? current = Path.GetFullPath(candidateFull).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(current) || Directory.Exists(current))
            {
                try
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    {
                        return true;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            if (string.Equals(current, normalizedRoot, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            current = Path.GetDirectoryName(current);
        }

        return false;
    }

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "item";
        }

        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new(name.Where(c => !invalid.Contains(c) && c != '\0').ToArray());
        cleaned = cleaned.Replace("..", "_", StringComparison.Ordinal).Trim(' ', '.');
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return "item";
        }

        string baseName = Path.GetFileNameWithoutExtension(cleaned);
        if (ReservedDeviceNames.Contains(cleaned) || ReservedDeviceNames.Contains(baseName))
        {
            cleaned = "_" + cleaned;
        }

        return cleaned;
    }
}
