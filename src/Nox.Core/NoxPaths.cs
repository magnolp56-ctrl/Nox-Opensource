namespace Nox.Core;

/// <summary>
/// Zentrale, benutzerbezogene Datenpfade für Nox (keine Adminrechte erforderlich).
/// </summary>
public sealed class NoxPaths
{
    public NoxPaths(string? rootDirectory = null)
    {
        RootDirectory = string.IsNullOrWhiteSpace(rootDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nox")
            : Path.GetFullPath(rootDirectory);

        ConfigDirectory = Path.Combine(RootDirectory, "config");
        DataDirectory = Path.Combine(RootDirectory, "data");
        LogsDirectory = Path.Combine(RootDirectory, "logs");
        BackupsDirectory = Path.Combine(RootDirectory, "backups");
        SettingsFilePath = Path.Combine(ConfigDirectory, "settings.json");
        DatabaseFilePath = Path.Combine(DataDirectory, "nox-memory.db");
    }

    public string RootDirectory { get; }
    public string ConfigDirectory { get; }
    public string DataDirectory { get; }
    public string LogsDirectory { get; }
    public string BackupsDirectory { get; }
    public string SettingsFilePath { get; }
    public string DatabaseFilePath { get; }

    public static string? FindSourceRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Nox.sln")) &&
                File.Exists(Path.Combine(dir.FullName, "src", "Nox.Desktop", "Nox.Desktop.csproj")))
                return dir.FullName;
        }

        return null;
    }

    public static IEnumerable<FileInfo> EnumerateSourceFiles(string root, CancellationToken cancellationToken = default)
    {
        var options = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Hidden };
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));
        while (pending.TryPop(out var dir))
        {
            foreach (var item in dir.EnumerateFileSystemInfos("*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (item is DirectoryInfo sub)
                {
                    if (sub.Name.ToLowerInvariant() is not ("bin" or "obj" or ".git" or ".vs" or "node_modules" or "publish" or "builds"))
                        pending.Push(sub);
                }
                else if (item is FileInfo file && file.Extension.ToLowerInvariant() is ".cs" or ".csproj")
                    yield return file;
            }
        }
    }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(ConfigDirectory);
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(BackupsDirectory);
    }
}
