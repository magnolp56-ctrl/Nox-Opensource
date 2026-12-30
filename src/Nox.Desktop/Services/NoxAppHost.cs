using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nox.ApiHub;
using Nox.Browser;
using Nox.Connect;
using Nox.Contracts;
using Nox.Contracts.Events;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Memory;
using Nox.Contracts.Platform;
using Nox.Contracts.Sdk;
using Nox.Contracts.Security;
using Nox.Core;
using Nox.Gaming;
using Nox.Intelligence;
using Nox.Memory;
using Nox.Platform.Windows;
using Nox.Security;

namespace Nox.Desktop.Services;

/// <summary>
/// Zentraler Dependency-Injection-Container und Laufzeit-Host für Nox.Desktop (V2).
/// </summary>
public sealed class NoxAppHost : IDisposable
{
    public ServiceProvider Services { get; private set; } = null!;
    public NoxPaths Paths { get; private set; } = null!;
    public NoxSettingsStore SettingsStore { get; private set; } = null!;
    public NoxSettingsModel Settings { get; set; } = new();
    public ILogger Logger { get; private set; } = null!;
    public NoxFileLoggerProvider FileLoggerProvider { get; private set; } = null!;
    public INoxEventBus EventBus { get; private set; } = null!;
    public INotificationCenter Notifications { get; private set; } = null!;
    public IModuleRegistry ModuleRegistry { get; private set; } = null!;
    public IHardwareMonitor HardwareMonitor { get; private set; } = null!;
    public IProcessMonitor ProcessMonitor { get; private set; } = null!;
    public IPowerSchemeService PowerSchemes { get; private set; } = null!;
    public IDisplayInfoService DisplayInfo { get; private set; } = null!;
    public IBrightnessService BrightnessService { get; private set; } = null!;
    public IAppCatalogService AppCatalog { get; private set; } = null!;
    public IAudioControlService AudioControl { get; private set; } = null!;
    public INetworkStatusService NetworkStatus { get; private set; } = null!;
    public IProcessLauncher ProcessLauncher { get; private set; } = null!;
    public IAutostartService AutostartService { get; private set; } = null!;
    public ICredentialStore CredentialStore { get; private set; } = null!;
    public IPermissionBroker PermissionBroker { get; private set; } = null!;
    public IMemoryStore MemoryStore { get; private set; } = null!;
    public AiProviderHub ProviderHub { get; private set; } = null!;
    public NoxToolRegistry ToolRegistry { get; private set; } = null!;
    public NoxAssistantService Assistant { get; private set; } = null!;
    public BrowserSessionManager BrowserSessions { get; private set; } = null!;
    public GamingMonitorService GamingMonitor { get; private set; } = null!;
    public NoxWindowStateManager WindowManager { get; private set; } = null!;
    public WindowsShellIntegrationHost ShellHost { get; private set; } = null!;
    public IVoiceSynthesizer VoiceSynthesizer { get; private set; } = null!;
    public IVoiceRecognizer VoiceRecognizer { get; private set; } = null!;
    public IWakeWordEngine WakeWordEngine { get; private set; } = null!;
    public NoxProactiveEngine ProactiveEngine { get; private set; } = new();
    public WakeWordMatcher WakeWordMatcher { get; private set; } = new();
    public NoxVoiceState CurrentVoiceState { get; private set; } = NoxVoiceState.Idle;
    public NoxAgentSupervisor AgentSupervisor { get; private set; } = new();
    public NoxSkillEngine SkillEngine { get; private set; } = new();
    public NoxToolMetadataCatalog ToolMetadataCatalog { get; private set; } = new();
    public NoxAutomationEngine AutomationEngine { get; private set; } = new();
    public NoxMasterAgent MasterAgent { get; private set; } = null!;
    public NoxMcpRouter McpRouter { get; private set; } = new();
    public NoxMcpInspector McpInspector { get; private set; } = new();
    public NoxMcpGateway McpGateway { get; private set; } = null!;
    public NoxControlPlane ControlPlane { get; private set; } = null!;
    public NoxConnectChannel Connect { get; private set; } = null!;
    public bool CanConnect => !ControlPlane.EmergencyStopActive &&
        Settings.NetworkMode is NoxNetworkMode.LocalNetwork or NoxNetworkMode.AllowApprovedCloud &&
        Settings.PrivacyMode != NoxPrivacyMode.OfflineNoApi;
    public List<Nox.Contracts.Agents.NoxMcpServerConfig> McpServers { get; } = [];
    public System.Collections.Concurrent.ConcurrentDictionary<string, McpStdioClient> ActiveMcpClients { get; } = new(StringComparer.OrdinalIgnoreCase);

    public event Action<NoxSettingsModel>? SettingsChanged;
    public event Action<NoxViewKind>? NavigateRequested;
    public event Action<NoxRouteDecision>? RouteRequested;
    public event Action<string, bool, string>? QuickPromptRequested;
    public event Action<string>? ToastRequested;
    public event Action<NoxVoiceState, string>? VoiceStateChanged;
    public event Action? VoiceOverlayRequested;
    public event Action? EmergencyStopChanged;

    public void SetEmergencyStop(bool stopped)
    {
        if (stopped)
        {
            ControlPlane.TriggerEmergencyStop();
            Connect.Stop();
            foreach (var key in ActiveMcpClients.Keys.ToList())
            {
                if (ActiveMcpClients.TryRemove(key, out var client)) client.Dispose();
            }
        }
        else
        {
            ControlPlane.ResetEmergencyStop();
        }
        EmergencyStopChanged?.Invoke();
    }

    public void InitializeSync()
    {
        Paths = new NoxPaths();
        Paths.EnsureDirectories();
        FileLoggerProvider = new NoxFileLoggerProvider(Paths.LogsDirectory);

        var sc = new ServiceCollection();
        sc.AddLogging(b =>
        {
            b.SetMinimumLevel(LogLevel.Information);
            b.AddProvider(FileLoggerProvider);
        });

        sc.AddSingleton(Paths);
        sc.AddSingleton<NoxSettingsStore>();
        sc.AddSingleton<INoxEventBus, NoxEventBus>();
        sc.AddSingleton<INotificationCenter>(sp => new NoxNotificationCenter(sp.GetRequiredService<INoxEventBus>()));
        sc.AddSingleton<IModuleRegistry, NoxModuleRegistry>();
        sc.AddSingleton<ISecretProtector, WindowsDpapiProtector>();
        sc.AddSingleton<ICredentialStore, WindowsCredentialStore>();
        sc.AddSingleton(sp => new SqliteMemoryStore(Paths.DatabaseFilePath, sp.GetRequiredService<ISecretProtector>()));
        sc.AddSingleton<IMemoryStore>(sp => sp.GetRequiredService<SqliteMemoryStore>());
        sc.AddSingleton<IAuditSink>(sp => sp.GetRequiredService<SqliteMemoryStore>());
        sc.AddSingleton<IPermissionBroker, PermissionBroker>();
        sc.AddSingleton<WindowsHardwareMonitor>();
        sc.AddSingleton<IHardwareMonitor>(sp => sp.GetRequiredService<WindowsHardwareMonitor>());
        sc.AddSingleton<IProcessMonitor, WindowsProcessMonitor>();
        sc.AddSingleton<IPowerSchemeService, WindowsPowerSchemeService>();
        sc.AddSingleton<IDisplayInfoService, WindowsDisplayInfoService>();
        sc.AddSingleton<IBrightnessService, WindowsBrightnessService>();
        sc.AddSingleton<IAppCatalogService, WindowsAppCatalog>();
        sc.AddSingleton<IAudioControlService, WindowsAudioControl>();
        sc.AddSingleton<INetworkStatusService, WindowsNetworkStatus>();
        sc.AddSingleton<IProcessLauncher, WindowsProcessLauncher>();
        sc.AddSingleton<IAutostartService, WindowsAutostartService>();
        sc.AddSingleton(sp => new AiProviderHub(sp.GetRequiredService<ICredentialStore>()));
        sc.AddSingleton<NoxToolRegistry>();
        sc.AddSingleton<NoxAssistantService>();
        sc.AddSingleton<BrowserSessionManager>();
        sc.AddSingleton(sp => new GamingMonitorService(
            sp.GetRequiredService<IProcessMonitor>(),
            sp.GetRequiredService<IHardwareMonitor>(),
            sp.GetRequiredService<INoxEventBus>()));

        Services = sc.BuildServiceProvider();

        Logger = Services.GetRequiredService<ILogger<NoxAppHost>>();
        SettingsStore = Services.GetRequiredService<NoxSettingsStore>();
        EventBus = Services.GetRequiredService<INoxEventBus>();
        Notifications = Services.GetRequiredService<INotificationCenter>();
        ModuleRegistry = Services.GetRequiredService<IModuleRegistry>();
        HardwareMonitor = Services.GetRequiredService<IHardwareMonitor>();
        ProcessMonitor = Services.GetRequiredService<IProcessMonitor>();
        PowerSchemes = Services.GetRequiredService<IPowerSchemeService>();
        DisplayInfo = Services.GetRequiredService<IDisplayInfoService>();
        BrightnessService = Services.GetRequiredService<IBrightnessService>();
        AppCatalog = Services.GetRequiredService<IAppCatalogService>();
        AudioControl = Services.GetRequiredService<IAudioControlService>();
        NetworkStatus = Services.GetRequiredService<INetworkStatusService>();
        ProcessLauncher = Services.GetRequiredService<IProcessLauncher>();
        AutostartService = Services.GetRequiredService<IAutostartService>();
        CredentialStore = Services.GetRequiredService<ICredentialStore>();
        PermissionBroker = Services.GetRequiredService<IPermissionBroker>();
        MemoryStore = Services.GetRequiredService<IMemoryStore>();
        ProviderHub = Services.GetRequiredService<AiProviderHub>();
        ToolRegistry = Services.GetRequiredService<NoxToolRegistry>();
        Assistant = Services.GetRequiredService<NoxAssistantService>();
        BrowserSessions = Services.GetRequiredService<BrowserSessionManager>();
        GamingMonitor = Services.GetRequiredService<GamingMonitorService>();
        WindowManager = new NoxWindowStateManager();

        // 12 sichere Basis-Tools registrieren (alle laufen über IPermissionBroker)
        ToolRegistry.Register(new GetCurrentTimeTool());
        ToolRegistry.Register(new GetSystemStatusTool(HardwareMonitor));
        ToolRegistry.Register(new SearchInstalledAppsTool(AppCatalog));
        ToolRegistry.Register(new LaunchAppTool(AppCatalog, ProcessLauncher));
        ToolRegistry.Register(new SearchMemoryTool(MemoryStore));
        ToolRegistry.Register(new GetRunningProcessesTool(ProcessMonitor));
        ToolRegistry.Register(new AnalyzeResourcesTool(HardwareMonitor, ProcessMonitor));
        ToolRegistry.Register(new SearchAuthorizedFilesTool(() => Settings.AuthorizedFolders));
        ToolRegistry.Register(new AnalyzeProjectFolderTool(() => Settings.AuthorizedFolders));
        ToolRegistry.Register(new OpenWindowsSettingsTool(ProcessLauncher));
        ToolRegistry.Register(new ReadErrorLogsTool(Paths));
        ToolRegistry.Register(new DiagnoseNoxTool(Paths, ModuleRegistry, AutostartService));

        // Entkoppelt vom UI-SynchronizationContext laden, um WinUI-Deadlocks auszuschließen
        Settings = Task.Run(() => SettingsStore.LoadAsync()).GetAwaiter().GetResult();
        Task.Run(() => MemoryStore.InitializeAsync()).GetAwaiter().GetResult();

        bool realAutostart = AutostartService.IsEnabled();
        if (Settings.AutostartEnabled != realAutostart)
        {
            Settings = Settings with { AutostartEnabled = realAutostart };
        }

        ApplyPerformanceProfileToServices(Settings.PerformanceProfile);

        // Module registrieren (für Diagnose, Settings & Events)
        foreach (ModuleStatusInfo m in FeatureRegistry.GetCatalog())
        {
            ModuleRegistry.Register(new NoxModuleDescriptor(
                m.ModuleName, m.ModuleName, NoxConstants.AppVersion, NoxConstants.ContractVersion,
                m.Status, m.Notes, IsCore: m.ModuleName is "Nox.Contracts" or "Nox.Core" or "Nox.Security"));
        }

        Notifications.Push(
            "Nox bereit",
            $"Nox {NoxConstants.DisplayVersion} läuft lokal ({Settings.PrivacyMode}, Autostart: {(realAutostart ? "Aktiv" : "Aus")}).",
            NotificationSeverity.Info,
            "Nox.Core");

        ShellHost = new WindowsShellIntegrationHost();

        VoiceSynthesizer = new WindowsSpeechSynthesizer();
        VoiceRecognizer = new WindowsSpeechRecognizer();
        WakeWordEngine = new LocalWakeWordEngine();

        ToolMetadataCatalog.RegisterDefaultMetadataForBuiltInTools();
        AutomationEngine.SeedDefaultSafeRules();
        string? skillsDir = FindSkillsDirectory();
        if (skillsDir is not null) SkillEngine.LoadFromDirectory(skillsDir);
        MasterAgent = new NoxMasterAgent(ToolRegistry, AgentSupervisor, SkillEngine, MemoryStore);
        McpRouter.RegisterNativeReadOnlyCatalog();
        McpGateway = new NoxMcpGateway(McpRouter, PermissionBroker, McpInspector);
        ControlPlane = new NoxControlPlane(AgentSupervisor, McpGateway);
        Connect = new NoxConnectChannel(Path.Combine(Paths.DataDirectory, "devices.v1.bin"),
            Services.GetRequiredService<ISecretProtector>(), PermissionBroker,
            () => WindowsDeviceIdentity.OpenCertificate(), () => CanConnect);

        // Dynamische V6.1 Capability Registry befüllen (100 % ehrlich zur Laufzeit!)
        var voices = VoiceSynthesizer.GetVoices();
        Assistant.CapabilityRegistry.RegisterOrUpdate(new NoxCapabilityInfo(
            "voice.tts", "Sprachausgabe (TTS)", "Sprache",
            VoiceSynthesizer.IsAvailable, RequiresInternet: false, RequiresPaidApi: false,
            voices.Count > 0 ? $"{voices.Count} lokale Stimme(n): {string.Join(", ", voices.Select(v => v.DisplayName))}" : "Keine lokale Stimme erkannt."));
        Assistant.CapabilityRegistry.RegisterOrUpdate(new NoxCapabilityInfo(
            "voice.stt", "Spracheingabe (Push-to-Talk)", "Sprache",
            VoiceRecognizer.IsAvailable, RequiresInternet: true, RequiresPaidApi: false,
            "Windows SpeechRecognizer (setzt ggf. ‚Online-Spracherkennung‘ in Windows-Datenschutz voraus)."));
        Assistant.CapabilityRegistry.RegisterOrUpdate(new NoxCapabilityInfo(
            "voice.wakeword", "Lokales Wake Word (‚Nox‘)", "Sprache",
            WakeWordEngine.SupportsContinuousLocalDetection, RequiresInternet: false, RequiresPaidApi: false,
            WakeWordEngine.StatusMessage));
        Assistant.CapabilityRegistry.RegisterOrUpdate(new NoxCapabilityInfo(
            "research.web", "Live-Websuche", "Recherche",
            false, RequiresInternet: true, RequiresPaidApi: true,
            "Keine Such-API verbunden — Nox erfindet keine Quellen oder Web-Ergebnisse."));
        Assistant.CapabilityRegistry.RegisterOrUpdate(new NoxCapabilityInfo(
            "vision.analyze", "Bild-/Bildschirmanalyse", "Vision",
            Settings.VisionContextEnabled && NoxVisionFoundation.ModelSupportsVision(Settings.ActiveModel),
            RequiresInternet: false, RequiresPaidApi: false,
            "Erfordert explizite Freigabe und ein bildfähiges Modell."));
        Assistant.CapabilityRegistry.RegisterOrUpdate(new NoxCapabilityInfo(
            "memory.sqlite", "Lokales Gedächtnis, Aufgaben & Projekte", "Gedächtnis",
            true, RequiresInternet: false, RequiresPaidApi: false,
            "SQLite lokal mit optionaler DPAPI-Verschlüsselung."));

        Logger.LogInformation("Nox gestartet. Version={Version}, Profile={Profile}, Privacy={Privacy}, Network={Network}, VisualMode={Visual}, TtsVoices={Voices}",
            NoxConstants.AppVersion, Settings.PerformanceProfile, Settings.PrivacyMode, Settings.NetworkMode, Settings.VisualMode, voices.Count);
    }

    public void ApplyPerformanceProfileToServices(NoxPerformanceProfile profile)
    {
        if (HardwareMonitor is WindowsHardwareMonitor whm)
        {
            whm.EnableGpuSampling = AdaptivePerformanceProfiles.GetSpec(profile).EnableGpuSampling;
        }
    }

    public async Task UpdateSettingsAsync(NoxSettingsModel next)
    {
        Settings = next;
        if (!CanConnect) Connect.Stop();
        ApplyPerformanceProfileToServices(next.PerformanceProfile);
        await SettingsStore.SaveAsync(next);
        EventBus.Publish(new NoxEvent("settings.updated", "Nox.Desktop", next.VisualMode.ToString()));
        SettingsChanged?.Invoke(next);
    }

    public void RequestNavigate(NoxViewKind view) => NavigateRequested?.Invoke(view);

    public void RequestRoute(NoxRouteDecision decision) => RouteRequested?.Invoke(decision);

    public void RequestQuickPrompt(string prompt, bool isUntrustedOrigin = false, string untrustedSourceLabel = "external")
    {
        NavigateRequested?.Invoke(NoxViewKind.Intelligence);
        QuickPromptRequested?.Invoke(prompt, isUntrustedOrigin, untrustedSourceLabel);
    }

    public void ShowToast(string message) => ToastRequested?.Invoke(message);

    public void SetVoiceState(NoxVoiceState state, string statusText = "")
    {
        CurrentVoiceState = state;
        VoiceStateChanged?.Invoke(state, statusText);
    }

    public void RequestVoiceOverlay() => VoiceOverlayRequested?.Invoke();

    public async Task SpeakReplyAsync(string text)
    {
        if (!VoiceSynthesizer.IsAvailable)
        {
            SetVoiceState(NoxVoiceState.Offline, "Keine lokale Stimme verfügbar.");
            return;
        }
        SetVoiceState(NoxVoiceState.Speaking, "Nox spricht …");
        var res = await VoiceSynthesizer.SpeakAsync(text, new NoxVoiceSynthesisOptions(
            VoiceId: Settings.VoiceId,
            Rate: Settings.VoiceRate,
            Pitch: Settings.VoicePitch,
            Volume: Settings.VoiceVolume,
            Language: Settings.VoiceLanguage));
        SetVoiceState(res.Succeeded ? NoxVoiceState.Idle : NoxVoiceState.Idle, res.Message);
    }

    public void StopSpeaking()
    {
        VoiceSynthesizer.Stop();
        SetVoiceState(NoxVoiceState.Idle, "Sprachausgabe gestoppt.");
    }

    public static string? FindSkillsDirectory()
    {
        string skills = Path.Combine(AppContext.BaseDirectory, "skills");
        return Directory.Exists(skills) ? skills : null;
    }

    public static string? FindMcpServerExe()
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "Nox.McpServer.exe");
        return File.Exists(exe) ? exe : null;
    }

    public string L(string key) => NoxLocalization.Get(key, Settings.Language);

    public static bool TryStartRecoveryTool(out string error) => TryStartSiblingExe("Nox.Recovery", "Nox.Recovery.exe", out error);

    public static bool TryStartNoxNotesApp(out string error) => TryStartSiblingExe("Nox.Apps.Notes", "Nox.Notes.exe", out error, isX64WinUi: true);

    private static bool TryStartSiblingExe(string projectFolder, string exeName, out string error, bool isX64WinUi = false)
    {
        error = string.Empty;
        try
        {
            string baseDir = AppContext.BaseDirectory;
            var candidates = new List<string>
            {
                Path.Combine(baseDir, exeName),
                Path.Combine(baseDir, "apps", projectFolder, exeName)
            };
            if (NoxPaths.FindSourceRoot() is { } sourceRoot)
            {
                string bin = Path.Combine(sourceRoot, "src", projectFolder, "bin");
                foreach (string config in new[] { "Release", "Debug" })
                    candidates.Add(isX64WinUi
                        ? Path.Combine(bin, "x64", config, "net10.0-windows10.0.22621.0", "win-x64", exeName)
                        : Path.Combine(bin, config, "net10.0-windows10.0.22621.0", exeName));
            }

            string? exe = candidates.FirstOrDefault(File.Exists);
            if (exe is null)
            {
                error = $"{exeName} wurde nicht gefunden (bitte Solution vollständig kompilieren).";
                return false;
            }

            Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public void Dispose()
    {
        Connect?.Dispose();
        try { foreach (var c in ActiveMcpClients.Values) c.Dispose(); } catch { }
        try { (VoiceSynthesizer as IDisposable)?.Dispose(); } catch { }
        try { (VoiceRecognizer as IDisposable)?.Dispose(); } catch { }
        try { ShellHost?.Dispose(); } catch { }
        try { ProviderHub?.Dispose(); } catch { }
        try { (MemoryStore as IDisposable)?.Dispose(); } catch { }
        try { Services?.Dispose(); } catch { }
        try { FileLoggerProvider?.Dispose(); } catch { }
    }
}
