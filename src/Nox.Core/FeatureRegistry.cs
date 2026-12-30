using Nox.Contracts;

namespace Nox.Core;

public sealed record ModuleStatusInfo(string ModuleName, string Phase, FeatureStatus Status, string Notes);

/// <summary>
/// Transparente Übersicht über implementierte, getestete und vorbereitete Nox-Module.
/// </summary>
public static class FeatureRegistry
{
    public static IReadOnlyList<ModuleStatusInfo> GetCatalog() =>
    [
        new("Nox.Contracts", "V8.0", FeatureStatus.Tested, "Plattformunabhängige Verträge v1.10.0 inkl. Events, Browser, Gaming, Agenten, Connect & SDK"),
        new("Nox.Core", "V8.0", FeatureStatus.Tested, "Konfiguration v5, Branding/Farb-Tokens, Event-Bus, Benachrichtigungen, Modul-Registry, Adaptive Profile"),
        new("Nox.Security", "V8.0", FeatureStatus.Tested, "Permission Broker Level 0–5, PathGuard (inkl. Reparse-Point-Schutz), URL-Schutz, SecretRedactor"),
        new("Nox.Memory", "V6.1/V8.0", FeatureStatus.Tested, "Lokaler SQLite-Speicher mit Gesprächen, Favoriten, Aufgaben, Projekten, DPAPI-Verschlüsselung & Audit"),
        new("Nox.Platform.Windows", "V5–V8", FeatureStatus.Tested, "Telemetrie, Prozesse, Audio COM, Energieprofile, Display/DPI, Tray, Hotkeys, CNG-Identität"),
        new("Nox.Recovery", "V2–V8", FeatureStatus.Tested, "Unabhängiges Recovery-Werkzeug ohne WinUI-3-Abhängigkeit"),
        new("Nox.Design", "V5.2/V8.0", FeatureStatus.Implemented, "Liquid-Glass-Designsystem, Mica/Acrylic-Fallback, dynamische Akzentfarben & Motion"),
        new("Nox.Desktop", "V4–V8", FeatureStatus.Implemented, "Native WinUI 3 Shell mit konfigurierbarem Dock, 22-Kategorie-Einstellungen & Live-Branding"),
        new("Nox.ApiHub", "V5–V8", FeatureStatus.Tested, "8 Provider-Typen, Redirect-Schutz (AllowAutoRedirect=false), Streaming, Fallback, Limits"),
        new("Nox.Intelligence", "V6–V7", FeatureStatus.Tested, "12 Tools, Agenten-Supervisor, Skills, Evolution-Selbstanalyse, Offline-Diagnosemodus"),
        new("Nox.McpServer", "V7.0", FeatureStatus.Tested, "Lokaler StdIO-MCP-Server mit 7 schreibgeschützten Werkzeugen & Health-Ressource"),
        new("Nox.Browser", "V6.0", FeatureStatus.Implemented, "WebView2 Evergreen Tabs, Workspaces, Tracking-Filter, Popup-/Schema-Schutz, KI-Übergabe"),
        new("Nox.Gaming", "V2–V5", FeatureStatus.Tested, "Spieleerkennung, umkehrbarer Gaming-Modus, Vorher/Nachher-Telemetrie"),
        new("Nox.SDK", "V2–V8", FeatureStatus.Tested, "Wiederverwendbares SDK V1 (Manifest, Scoped Storage, Settings, Diagnostik, Permissions)"),
        new("Nox.Apps.Notes", "V2–V8", FeatureStatus.Implemented, "Eigenständige SDK-Beispielanwendung (funktioniert unabhängig vom Desktop)"),
        new("Nox.Voice", "Später", FeatureStatus.Prepared, "Push-to-Talk aktiv; lokale Wake-Word-Engine noch nicht integriert"),
        new("Nox.Agents / Coding", "V6.2", FeatureStatus.Implemented, "Master Agent, MTP-Planer, 12 Profile, Skills, MCP Hub & Read-Only-Git-Inspektion"),
        new("Nox.Installer / Update", "Später", FeatureStatus.Prepared, "Vorschau-ZIP-Skript vorhanden; Code-Signing & MSIX folgen"),
        new("Nox Mobile (Android)", "Geplant", FeatureStatus.Prepared, "Plattformunabhängige Verträge vorbereitet"),
        new("Nox Watch (Wear OS)", "Geplant", FeatureStatus.Prepared, "Plattformunabhängige Verträge vorbereitet"),
        new("Nox.Connect", "V8.0", FeatureStatus.Implemented, "Windows-Vorschau · Geräte koppeln, QR-Einladung, Text freigeben & widerrufen")
    ];
}
