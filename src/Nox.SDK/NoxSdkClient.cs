using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nox.Contracts;
using Nox.Contracts.Events;
using Nox.Contracts.Sdk;
using Nox.Contracts.Security;
using Nox.Core;
using Nox.Security;

namespace Nox.SDK;

/// <summary>
/// Wiederverwendbarer Einstiegspunkt für eigene Nox-Anwendungen (sowohl integriert als auch eigenständig).
/// Jede Anwendung erhält einen isolierten, PathGuard-geschützten Speicherbereich unter %LocalAppData%\Nox\apps\{appId}.
/// </summary>
public sealed class NoxSdkClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public NoxAppManifest Manifest { get; }
    public string AppDataDirectory { get; }
    public string LogsDirectory { get; }
    public NoxDesignTokenPalette DesignTokens => NoxDesignTokens.DarkPalette;
    public INoxEventBus EventBus { get; }
    public INotificationCenter Notifications { get; }
    public IPermissionBroker Permissions { get; }
    public ILogger Logger { get; }

    private readonly NoxFileLoggerProvider _loggerProvider;

    public NoxSdkClient(NoxAppManifest manifest, string? baseRootDirectory = null, INoxEventBus? eventBus = null)
    {
        Manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        if (string.IsNullOrWhiteSpace(manifest.AppId))
        {
            throw new ArgumentException("AppId im Manifest darf nicht leer sein.", nameof(manifest));
        }

        string safeAppId = PathGuard.SanitizeFileName(manifest.AppId);
        string root = string.IsNullOrWhiteSpace(baseRootDirectory)
            ? new NoxPaths().RootDirectory
            : Path.GetFullPath(baseRootDirectory);

        AppDataDirectory = Path.Combine(root, "apps", safeAppId);
        LogsDirectory = Path.Combine(AppDataDirectory, "logs");
        Directory.CreateDirectory(AppDataDirectory);
        Directory.CreateDirectory(LogsDirectory);

        EventBus = eventBus ?? new NoxEventBus();
        Notifications = new NoxNotificationCenter(EventBus);
        Permissions = new PermissionBroker(new InMemoryAuditSink());
        _loggerProvider = new NoxFileLoggerProvider(LogsDirectory);
        Logger = _loggerProvider.CreateLogger($"Nox.App.{safeAppId}");

        PersistManifest();
        Logger.LogInformation("Nox SDK App initialisiert: {Name} v{Version} (SDK {Sdk})",
            manifest.Name, manifest.Version, manifest.SdkContractVersion);
    }

    public bool TryWriteScopedJson<T>(string relativeFileName, T value, out string error)
    {
        error = string.Empty;
        if (!PathGuard.TryResolveSafePath(AppDataDirectory, relativeFileName, out string targetPath, out error))
        {
            return false;
        }

        try
        {
            string? dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string temp = targetPath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, JsonOptions));
            File.Move(temp, targetPath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            error = SecretRedactor.Redact(ex.Message);
            return false;
        }
    }

    public T? ReadScopedJson<T>(string relativeFileName)
    {
        if (!PathGuard.TryResolveSafePath(AppDataDirectory, relativeFileName, out string targetPath, out _))
        {
            return default;
        }

        if (!File.Exists(targetPath))
        {
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(targetPath), JsonOptions);
        }
        catch
        {
            return default;
        }
    }

    public PermissionDecision CheckPermission(string actionId, string description, PermissionLevel level, bool userConfirmed = false)
    {
        PermissionLevel ceiling = Manifest.RequestedPermissions.Count > 0
            ? Manifest.RequestedPermissions.Max()
            : PermissionLevel.Level0ReadInfo;
        return Permissions.Evaluate(new PermissionRequest(actionId, description, level, Manifest.AppId), ceiling, userConfirmed);
    }

    private void PersistManifest() => _ = TryWriteScopedJson("manifest.json", Manifest, out _);

    public void Dispose() => _loggerProvider.Dispose();
}

public sealed record NoxNoteDocument(
    string Id,
    string Title,
    string Body,
    string Tag,
    bool IsPinned,
    DateTimeOffset UpdatedAtUtc);

/// <summary>
/// Gemeinsamer Notiz-Speicher (Basis für die Beispielanwendung Nox Notes).
/// </summary>
public sealed class NoxNotesStore
{
    private const string FileName = "notes.json";
    private readonly NoxSdkClient _sdk;
    private readonly List<NoxNoteDocument> _notes;

    public NoxNotesStore(NoxSdkClient sdk)
    {
        _sdk = sdk ?? throw new ArgumentNullException(nameof(sdk));
        _notes = _sdk.ReadScopedJson<List<NoxNoteDocument>>(FileName) ??
        [
            new NoxNoteDocument(
                Id: "welcome",
                Title: "Willkommen bei Nox Notes",
                Body: "Diese Anwendung wurde mit dem Nox SDK V1 erstellt.\n\n• Läuft vollständig eigenständig (auch ohne laufenden Nox-Desktop).\n• Nutzt dieselben Design Tokens & den PathGuard-geschützten App-Speicher.\n• Unterstützt lokale Notizen, Suche, Pins und Textzusammenfassung.",
                Tag: "Nox SDK",
                IsPinned: true,
                UpdatedAtUtc: DateTimeOffset.UtcNow)
        ];
    }

    public IReadOnlyList<NoxNoteDocument> GetAll(string? query = null)
    {
        IEnumerable<NoxNoteDocument> items = _notes;
        if (!string.IsNullOrWhiteSpace(query))
        {
            items = items.Where(n =>
                n.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                n.Body.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                n.Tag.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        return items
            .OrderByDescending(n => n.IsPinned)
            .ThenByDescending(n => n.UpdatedAtUtc)
            .ToList();
    }

    public void Upsert(NoxNoteDocument note)
    {
        int idx = _notes.FindIndex(n => string.Equals(n.Id, note.Id, StringComparison.Ordinal));
        if (idx >= 0) _notes[idx] = note;
        else _notes.Insert(0, note);
        Save();
    }

    public void Delete(string id)
    {
        _notes.RemoveAll(n => string.Equals(n.Id, id, StringComparison.Ordinal));
        Save();
    }

    private void Save() => _ = _sdk.TryWriteScopedJson(FileName, _notes, out _);
}
