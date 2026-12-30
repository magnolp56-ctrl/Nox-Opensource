using Nox.Contracts.Platform;

namespace Nox.Platform.Windows;

/// <summary>
/// Entdeckt reale Windows-Anwendungen über Startmenü-Verknüpfungen (Benutzer & Alle Benutzer)
/// sowie dokumentierte Systemwerkzeuge — ohne Administratorrechte.
/// </summary>
public sealed class WindowsAppCatalog : IAppCatalogService, IDisposable
{
    private IReadOnlyList<InstalledAppEntry>? _cache;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<IReadOnlyList<InstalledAppEntry>> GetInstalledAppsAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_cache is not null && !forceRefresh)
            {
                return _cache;
            }

            List<InstalledAppEntry> list = await Task.Run(() => ScanApps(cancellationToken), cancellationToken).ConfigureAwait(false);
            _cache = list;
            return list;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static List<InstalledAppEntry> ScanApps(CancellationToken ct)
    {
        Dictionary<string, InstalledAppEntry> map = new(StringComparer.OrdinalIgnoreCase);

        AddBuiltIn(map, "windows-explorer", "Datei-Explorer", "explorer.exe", "System");
        AddBuiltIn(map, "windows-settings", "Windows-Einstellungen", "ms-settings:", "System");
        AddBuiltIn(map, "windows-notepad", "Editor (Notepad)", "notepad.exe", "Produktivität");
        AddBuiltIn(map, "windows-calc", "Rechner", "calc.exe", "Werkzeug");
        AddBuiltIn(map, "windows-taskmgr", "Task-Manager", "taskmgr.exe", "System");
        AddBuiltIn(map, "windows-terminal", "Terminal / PowerShell", "powershell.exe", "Entwicklung");

        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu)
        ];

        foreach (string root in roots.Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r)))
        {
            string programs = Path.Combine(root, "Programs");
            string scanDir = Directory.Exists(programs) ? programs : root;

            try
            {
                foreach (string lnk in Directory.EnumerateFiles(scanDir, "*.lnk", SearchOption.AllDirectories))
                {
                    ct.ThrowIfCancellationRequested();
                    string name = Path.GetFileNameWithoutExtension(lnk).Trim();
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (name.Contains("Uninstall", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Deinstall", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Readme", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!map.ContainsKey(name))
                    {
                        string? parent = Directory.GetParent(lnk)?.Name;
                        string category = string.Equals(parent, "Programs", StringComparison.OrdinalIgnoreCase)
                            ? "Anwendung"
                            : parent ?? "Anwendung";

                        map[name] = new InstalledAppEntry(
                            Id: $"lnk:{name.ToLowerInvariant()}",
                            DisplayName: name,
                            LaunchTarget: lnk,
                            Arguments: null,
                            Source: "Startmenü",
                            Category: category);
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { }
        }

        return map.Values.OrderBy(a => a.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static void AddBuiltIn(Dictionary<string, InstalledAppEntry> map, string id, string name, string target, string category) =>
        map[name] = new InstalledAppEntry(id, name, target, null, "Windows", category);

    public void Dispose() => _gate.Dispose();
}
