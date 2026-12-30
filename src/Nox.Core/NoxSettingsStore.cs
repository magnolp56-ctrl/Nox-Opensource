using System.Text.Json;
using System.Text.Json.Serialization;
using Nox.Contracts;
using Nox.Contracts.Sdk;

namespace Nox.Core;

/// <summary>
/// Atomarer, fehlertoleranter Einstellungs-Speicher mit Sicherungskopie (.bak).
/// </summary>
public sealed class NoxSettingsStore : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly NoxPaths _paths;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public NoxSettingsStore(NoxPaths paths)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    }

    public static NoxSettingsModel CreateDefaultSettings() => new()
    {
        SchemaVersion = 5,
        DesktopMode = NoxDesktopMode.ImmersiveDesktop,
        DesignProfile = NoxDesignProfile.Signature,
        MaterialVariant = NoxMaterialVariant.DarkGlass,
        WallpaperPreset = "nox-horizon",
        DockPinnedAppIds = ["home", "explorer", "browser", "terminal", "intelligence", "monitor", "gaming", "notes", "settings"],
        StartMenuPinnedAppIds = ["home", "explorer", "browser", "terminal", "intelligence", "monitor", "gaming", "notes", "calculator", "gallery", "appmanager", "settings"],
        ShortcutProfile = NoxShortcutProfile.NoxDefault,
        CustomShortcuts = NoxShortcutRegistry.GetProfileBindings(NoxShortcutProfile.NoxDefault),
        FileAssociations = NoxFileAssociationRegistry.CreateDefaults(),
        ExplorerFavorites = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        }.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
        Providers = DefaultProviders.CreateDefaults(),
        BrowserBookmarks =
        [
            new BrowserBookmark("bm-mslearn", "Microsoft Learn", "https://learn.microsoft.com/windows/apps/", DateTimeOffset.UtcNow),
            new BrowserBookmark("bm-apple-hig", "Apple HIG", "https://developer.apple.com/design/human-interface-guidelines/", DateTimeOffset.UtcNow),
            new BrowserBookmark("bm-github", "GitHub", "https://github.com", DateTimeOffset.UtcNow)
        ],
        GameProfiles =
        [
            new GameProfile("roblox", "Roblox", "RobloxPlayerBeta", "Roblox", AutoEnableGamingMode: false, Enabled: true, ReduceAnimations: true),
            new GameProfile("roblox-launcher", "Roblox Launcher", "RobloxPlayerLauncher", "Roblox", AutoEnableGamingMode: false, Enabled: true, ReduceAnimations: true),
            new GameProfile("minecraft", "Minecraft (Java)", "javaw", "Custom", AutoEnableGamingMode: false, Enabled: false, ReduceAnimations: true)
        ],
        AuthorizedFolders =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        ]
    };

    public async Task<NoxSettingsModel> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _paths.EnsureDirectories();
            if (!File.Exists(_paths.SettingsFilePath))
            {
                NoxSettingsModel defaults = CreateDefaultSettings();
                await SaveInternalAsync(defaults, cancellationToken).ConfigureAwait(false);
                return defaults;
            }

            try
            {
                string json = await File.ReadAllTextAsync(_paths.SettingsFilePath, cancellationToken).ConfigureAwait(false);
                NoxSettingsModel? loaded = JsonSerializer.Deserialize<NoxSettingsModel>(json, JsonOptions);
                return Normalize(loaded);
            }
            catch
            {
                string backup = _paths.SettingsFilePath + ".bak";
                if (File.Exists(backup))
                {
                    string backupJson = await File.ReadAllTextAsync(backup, cancellationToken).ConfigureAwait(false);
                    NoxSettingsModel? restored = JsonSerializer.Deserialize<NoxSettingsModel>(backupJson, JsonOptions);
                    return Normalize(restored);
                }

                return CreateDefaultSettings();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(NoxSettingsModel settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _paths.EnsureDirectories();
            await SaveInternalAsync(Normalize(settings), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ResetToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        NoxSettingsModel defaults = CreateDefaultSettings();
        await SaveAsync(defaults, cancellationToken).ConfigureAwait(false);
    }

    private async Task SaveInternalAsync(NoxSettingsModel settings, CancellationToken cancellationToken)
    {
        string tempPath = _paths.SettingsFilePath + ".tmp";
        string backupPath = _paths.SettingsFilePath + ".bak";
        string json = JsonSerializer.Serialize(settings, JsonOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        if (File.Exists(_paths.SettingsFilePath))
        {
            File.Copy(_paths.SettingsFilePath, backupPath, overwrite: true);
        }

        File.Move(tempPath, _paths.SettingsFilePath, overwrite: true);
    }

    private static NoxSettingsModel Normalize(NoxSettingsModel? loaded)
    {
        if (loaded is null)
        {
            return CreateDefaultSettings();
        }

        NoxSettingsModel defaults = CreateDefaultSettings();
        return loaded with
        {
            SchemaVersion = 5,
            BrandName = string.IsNullOrWhiteSpace(loaded.BrandName) ? defaults.BrandName : loaded.BrandName.Trim(),
            BrandTagline = string.IsNullOrWhiteSpace(loaded.BrandTagline) ? defaults.BrandTagline : loaded.BrandTagline.Trim(),
            UserProfile = (loaded.UserProfile ?? defaults.UserProfile) with
            {
                DisplayName = string.IsNullOrWhiteSpace(loaded.UserProfile?.DisplayName)
                    ? NoxConstants.OwnerDisplayName
                    : loaded.UserProfile.DisplayName.Trim()
            },
            UiFontScale = Math.Clamp(loaded.UiFontScale <= 0 ? 1.0 : loaded.UiFontScale, 0.85, 1.35),
            Providers = loaded.Providers is { Count: > 0 } ? loaded.Providers : defaults.Providers,
            BrowserBookmarks = loaded.BrowserBookmarks is { Count: > 0 } ? loaded.BrowserBookmarks : defaults.BrowserBookmarks,
            GameProfiles = loaded.GameProfiles is { Count: > 0 } ? loaded.GameProfiles : defaults.GameProfiles,
            AuthorizedFolders = loaded.AuthorizedFolders is { Count: > 0 } ? loaded.AuthorizedFolders : defaults.AuthorizedFolders,
            DockPinnedAppIds = loaded.DockPinnedAppIds is { Count: > 0 } ? loaded.DockPinnedAppIds : defaults.DockPinnedAppIds,
            StartMenuPinnedAppIds = loaded.StartMenuPinnedAppIds is { Count: > 0 } ? loaded.StartMenuPinnedAppIds : defaults.StartMenuPinnedAppIds,
            CustomShortcuts = loaded.CustomShortcuts is { Count: > 0 } ? loaded.CustomShortcuts : defaults.CustomShortcuts,
            FileAssociations = loaded.FileAssociations is { Count: > 0 } ? loaded.FileAssociations : defaults.FileAssociations,
            ExplorerFavorites = loaded.ExplorerFavorites is { Count: > 0 } ? loaded.ExplorerFavorites : defaults.ExplorerFavorites,
            TerminalFontSize = loaded.TerminalFontSize is >= 9 and <= 24 ? loaded.TerminalFontSize : defaults.TerminalFontSize,
            TerminalProfileId = string.IsNullOrWhiteSpace(loaded.TerminalProfileId) ? defaults.TerminalProfileId : loaded.TerminalProfileId,
            BrowserHomeUrl = string.IsNullOrWhiteSpace(loaded.BrowserHomeUrl) ? defaults.BrowserHomeUrl : loaded.BrowserHomeUrl,
            BrowserSearchEngine = string.IsNullOrWhiteSpace(loaded.BrowserSearchEngine) ? defaults.BrowserSearchEngine : loaded.BrowserSearchEngine,
            WallpaperPreset = string.IsNullOrWhiteSpace(loaded.WallpaperPreset) || loaded.WallpaperPreset == "nox-midnight" ? defaults.WallpaperPreset : loaded.WallpaperPreset,
            AccentColorHex = NoxDesignTokens.TryNormalizeHexColor(loaded.AccentColorHex, out string normAccent) ? normAccent : defaults.AccentColorHex,
            SecondaryAccentHex = NoxDesignTokens.TryNormalizeHexColor(loaded.SecondaryAccentHex, out string normSecondary) ? normSecondary : defaults.SecondaryAccentHex,
            CustomBackgroundHex = NoxDesignTokens.TryNormalizeHexColor(loaded.CustomBackgroundHex, out string normBg) ? normBg : null,
            SearchHotkeyDisplay = string.IsNullOrWhiteSpace(loaded.SearchHotkeyDisplay) ? defaults.SearchHotkeyDisplay : loaded.SearchHotkeyDisplay
        };
    }

    public void Dispose() => _gate.Dispose();
}
