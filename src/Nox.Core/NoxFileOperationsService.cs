using System.IO.Compression;
using Nox.Contracts;

namespace Nox.Core;

public sealed record NoxFileItemInfo(
    string FullPath,
    string Name,
    bool IsDirectory,
    long SizeBytes,
    DateTime LastModifiedLocal,
    string Extension);

public sealed record NoxOperationResult(bool Success, string Message, int ItemsProcessed = 0);

/// <summary>
/// Sichere, fehlertolerante Dateioperationen für Nox Explorer:
/// Copy/Move/Rename/NewFolder/NewFile/ZIP/Unzip, Konfliktbehandlung & Abbruch-Tokens.
/// </summary>
public static class NoxFileOperationsService
{
    public static IReadOnlyList<NoxFileItemInfo> ListDirectory(string directoryPath)
    {
        var di = new DirectoryInfo(directoryPath);
        if (!di.Exists) throw new DirectoryNotFoundException($"Ordner nicht gefunden: {directoryPath}");

        List<NoxFileItemInfo> result = [];
        foreach (FileSystemInfo entry in di.EnumerateFileSystemInfos())
        {
            try
            {
                bool isDir = entry is DirectoryInfo;
                long size = isDir ? 0 : ((FileInfo)entry).Length;
                result.Add(new NoxFileItemInfo(entry.FullName, entry.Name, isDir, size, entry.LastWriteTime, isDir ? string.Empty : entry.Extension.ToLowerInvariant()));
            }
            catch
            {
                // Geschützte oder kurzzeitig gesperrte Einträge überspringen
            }
        }
        return result;
    }

    public static string CreateFolder(string parentDir, string folderName)
    {
        string safeName = SanitizeName(folderName);
        string target = ResolveUniquePath(Path.Combine(parentDir, safeName), true);
        Directory.CreateDirectory(target);
        return target;
    }

    public static string CreateTextFile(string parentDir, string fileName, string initialContent = "")
    {
        string safeName = SanitizeName(fileName);
        string target = ResolveUniquePath(Path.Combine(parentDir, safeName), false);
        File.WriteAllText(target, initialContent);
        return target;
    }

    public static string Rename(string fullPath, string newName)
    {
        string safeName = SanitizeName(newName);
        string? parent = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(parent)) throw new InvalidOperationException("Stammverzeichnis kann nicht umbenannt werden.");
        string target = Path.Combine(parent, safeName);
        if (string.Equals(fullPath, target, StringComparison.OrdinalIgnoreCase)) return fullPath;
        if (File.Exists(target) || Directory.Exists(target)) throw new IOException($"‚{safeName}‘ existiert bereits.");

        if (Directory.Exists(fullPath)) Directory.Move(fullPath, target);
        else File.Move(fullPath, target);
        return target;
    }

    public static NoxOperationResult CopyOrMove(
        IReadOnlyList<string> sources,
        string destinationDir,
        bool move,
        NoxFileConflictPolicy conflictPolicy,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(destinationDir))
        {
            return new NoxOperationResult(false, "Zielordner existiert nicht.");
        }

        int count = 0;
        foreach (string src in sources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string name = Path.GetFileName(src.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.IsNullOrEmpty(name)) continue;

            string dest = Path.Combine(destinationDir, name);
            if (Directory.Exists(src))
            {
                if (IsSameOrChildDirectory(src, destinationDir))
                {
                    return new NoxOperationResult(false, $"Ordner ‚{name}‘ kann nicht in sich selbst kopiert/verschoben werden.", count);
                }

                if (File.Exists(dest))
                {
                    return new NoxOperationResult(false, $"Ordner ‚{name}‘ kann nicht über eine gleichnamige Datei kopiert/verschoben werden.", count);
                }

                if (Directory.Exists(dest))
                {
                    if (conflictPolicy == NoxFileConflictPolicy.Skip) continue;
                    if (conflictPolicy == NoxFileConflictPolicy.RenameCopy) dest = ResolveUniquePath(dest, true);
                }

                progress?.Report($"{(move ? "Verschiebe" : "Kopiere")} Ordner {name} …");
                CopyDirectoryRecursive(src, dest, conflictPolicy, cancellationToken);
                if (move && !string.Equals(src, dest, StringComparison.OrdinalIgnoreCase))
                {
                    Directory.Delete(src, recursive: true);
                }
                count++;
            }
            else if (File.Exists(src))
            {
                if (File.Exists(dest))
                {
                    if (conflictPolicy == NoxFileConflictPolicy.Skip) continue;
                    if (conflictPolicy == NoxFileConflictPolicy.RenameCopy) dest = ResolveUniquePath(dest, false);
                }

                progress?.Report($"{(move ? "Verschiebe" : "Kopiere")} {name} …");
                if (move)
                {
                    File.Move(src, dest, overwrite: conflictPolicy == NoxFileConflictPolicy.Overwrite);
                }
                else
                {
                    File.Copy(src, dest, overwrite: conflictPolicy == NoxFileConflictPolicy.Overwrite);
                }
                count++;
            }
        }

        return new NoxOperationResult(true, $"{count} Element(e) {(move ? "verschoben" : "kopiert")}.", count);
    }

    public static string CreateZipArchive(IReadOnlyList<string> sources, string archivePath)
    {
        string target = ResolveUniquePath(archivePath, false);
        using FileStream fs = new(target, FileMode.CreateNew);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);

        foreach (string src in sources)
        {
            if (File.Exists(src))
            {
                zip.CreateEntryFromFile(src, Path.GetFileName(src), CompressionLevel.Optimal);
            }
            else if (Directory.Exists(src))
            {
                string rootName = Path.GetFileName(src.TrimEnd(Path.DirectorySeparatorChar));
                var enumOpts = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint
                };
                foreach (string file in Directory.EnumerateFiles(src, "*", enumOpts))
                {
                    string rel = Path.GetRelativePath(src, file).Replace('\\', '/');
                    zip.CreateEntryFromFile(file, $"{rootName}/{rel}", CompressionLevel.Optimal);
                }
            }
        }

        return target;
    }

    public const int MaxZipEntries = 10_000;
    public const long MaxZipExtractedBytes = 512L * 1024 * 1024;

    public static string ExtractZipArchive(string zipPath, string destinationParent)
    {
        string folderName = Path.GetFileNameWithoutExtension(zipPath);
        string targetDir = ResolveUniquePath(Path.Combine(destinationParent, folderName), true);
        Directory.CreateDirectory(targetDir);

        string fullRoot = Path.GetFullPath(targetDir) + Path.DirectorySeparatorChar;
        using var archive = ZipFile.OpenRead(zipPath);
        if (archive.Entries.Count > MaxZipEntries)
        {
            throw new InvalidDataException($"Archiv überschreitet das Eintrags-Limit ({MaxZipEntries}).");
        }

        long totalExtracted = 0;
        byte[] buffer = new byte[81920];
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            // Unix-Symlink-Einträge blockieren (mode 0120000 in ExternalAttributes >> 16).
            int unixMode = (entry.ExternalAttributes >> 16) & 0xF000;
            if (unixMode == 0xA000)
            {
                throw new InvalidDataException($"Symlink-Archiv-Eintrag blockiert: {entry.FullName}");
            }

            // Zip-Slip Schutz!
            string destPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
            if (!destPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) && !string.Equals(destPath, Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Unsicherer Archivpfad blockiert: {entry.FullName}");
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(destPath);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                using Stream srcStream = entry.Open();
                using FileStream dstStream = new(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
                int read;
                while ((read = srcStream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    totalExtracted += read;
                    if (totalExtracted > MaxZipExtractedBytes)
                    {
                        throw new InvalidDataException($"Archiv überschreitet das Entpackgrößen-Limit ({MaxZipExtractedBytes / (1024 * 1024)} MiB).");
                    }

                    dstStream.Write(buffer, 0, read);
                }
            }
        }

        return targetDir;
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):0.0} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):0.00} GB";
    }

    public static string SanitizeName(string raw)
    {
        string trimmed = (raw ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) throw new ArgumentException("Name darf nicht leer sein.");
        char[] invalid = Path.GetInvalidFileNameChars();
        if (trimmed.IndexOfAny(invalid) >= 0) throw new ArgumentException("Name enthält ungültige Zeichen.");
        if (trimmed is "." or "..") throw new ArgumentException("Ungültiger Dateiname.");
        return trimmed;
    }

    public static string ResolveUniquePath(string desiredPath, bool isDirectory)
    {
        if (!File.Exists(desiredPath) && !Directory.Exists(desiredPath)) return desiredPath;
        string dir = Path.GetDirectoryName(desiredPath) ?? string.Empty;
        string baseName = isDirectory ? Path.GetFileName(desiredPath) : Path.GetFileNameWithoutExtension(desiredPath);
        string ext = isDirectory ? string.Empty : Path.GetExtension(desiredPath);
        for (int i = 2; i < 9999; i++)
        {
            string candidate = Path.Combine(dir, $"{baseName} ({i}){ext}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        }
        throw new IOException("Kein freier Dateiname verfügbar.");
    }

    private static bool IsSameOrChildDirectory(string sourceDir, string destDir)
    {
        string s = Path.GetFullPath(sourceDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string d = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return d.StartsWith(s, StringComparison.OrdinalIgnoreCase);
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destDir, NoxFileConflictPolicy policy, CancellationToken ct)
    {
        Directory.CreateDirectory(destDir);
        foreach (string file in Directory.EnumerateFiles(sourceDir))
        {
            ct.ThrowIfCancellationRequested();
            string dest = Path.Combine(destDir, Path.GetFileName(file));
            if (File.Exists(dest))
            {
                if (policy == NoxFileConflictPolicy.Skip) continue;
                if (policy == NoxFileConflictPolicy.RenameCopy) dest = ResolveUniquePath(dest, false);
            }
            File.Copy(file, dest, overwrite: policy == NoxFileConflictPolicy.Overwrite);
        }

        foreach (string sub in Directory.EnumerateDirectories(sourceDir))
        {
            ct.ThrowIfCancellationRequested();
            CopyDirectoryRecursive(sub, Path.Combine(destDir, Path.GetFileName(sub)), policy, ct);
        }
    }
}
