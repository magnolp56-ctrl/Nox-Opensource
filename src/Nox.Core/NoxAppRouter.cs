using Nox.Contracts.Sdk;

namespace Nox.Core;

public sealed record NoxRouteDecision(
    bool HandledByNox,
    string TargetAppId,
    string? Argument,
    bool IsWindowsFallback,
    string Reason);

/// <summary>
/// Zentrale Nox Native Experience Policy:
/// Jede Aktion, jeder Ordner, jede Datei und jede URL wird zuerst an die passende
/// native Nox-Anwendung geleitet — Windows dient nur als explizit gekennzeichneter Fallback.
/// </summary>
public static class NoxAppRouter
{
    private static readonly Dictionary<string, string> CommandMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["home"] = "home",
        ["hub"] = "home",
        ["apps"] = "launcher",
        ["launcher"] = "launcher",
        ["settings"] = "settings",
        ["einstellungen"] = "settings",
        ["ms-settings"] = "settings",
        ["explorer"] = "explorer",
        ["files"] = "explorer",
        ["dateien"] = "explorer",
        ["terminal"] = "terminal",
        ["shell"] = "terminal",
        ["powershell"] = "terminal",
        ["cmd"] = "terminal",
        ["monitor"] = "monitor",
        ["taskmgr"] = "monitor",
        ["systemmonitor"] = "monitor",
        ["performance"] = "monitor",
        ["browser"] = "browser",
        ["web"] = "browser",
        ["ki"] = "intelligence",
        ["ai"] = "intelligence",
        ["nox"] = "intelligence",
        ["intelligence"] = "intelligence",
        ["gaming"] = "gaming",
        ["game"] = "gaming",
        ["memory"] = "memory",
        ["audit"] = "memory",
        ["appmanager"] = "appmanager",
        ["programme"] = "appmanager",
        ["uninstall"] = "appmanager",
        ["notes"] = "notes",
        ["notizen"] = "notes",
        ["editor"] = "notes",
        ["calc"] = "calculator",
        ["calculator"] = "calculator",
        ["rechner"] = "calculator",
        ["gallery"] = "gallery",
        ["galerie"] = "gallery",
        ["photos"] = "gallery",
        ["diagnostics"] = "diagnostics",
        ["diagnose"] = "diagnostics",
        ["logs"] = "diagnostics",
        ["recovery"] = "diagnostics",
        ["agents"] = "agents",
        ["agent"] = "agents",
        ["skills"] = "agents",
        ["mcp"] = "agents",
        ["workflow"] = "agents",
        ["coding"] = "agents",
        ["evolution"] = "evolution",
        ["mcp-studio"] = "evolution",
        ["studio"] = "evolution",
        ["plugins"] = "evolution",
        ["connect"] = "devices",
        ["devices"] = "devices",
        ["geräte"] = "devices",
        ["geraete"] = "devices"
    };

    public static NoxRouteDecision RouteInput(string input, IReadOnlyList<NoxFileAssociation>? associations = null)
    {
        string raw = (input ?? string.Empty).Trim().Trim('"');
        if (string.IsNullOrEmpty(raw))
        {
            return new NoxRouteDecision(false, string.Empty, null, false, "Leere Eingabe.");
        }

        // 1. Direkte Nox-Kommandos
        string firstToken = raw.Split(' ', 2)[0];
        string? rest = raw.Length > firstToken.Length ? raw[firstToken.Length..].Trim() : null;
        if (CommandMap.TryGetValue(firstToken, out string? mappedApp))
        {
            return new NoxRouteDecision(true, mappedApp, rest, false, $"Nox Native Policy: ‚{firstToken}‘ → {mappedApp}.");
        }

        // 2. Web-URLs → Nox Browser (nur http/https zulässig)
        if (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return new NoxRouteDecision(true, "browser", raw, false, "Web-URL an Nox Browser übergeben.");
        }

        // 3. Existierende Verzeichnisse → Nox Explorer
        if (Directory.Exists(raw))
        {
            return new NoxRouteDecision(true, "explorer", raw, false, "Ordner an Nox Explorer übergeben.");
        }

        // 4. Existierende Dateien → Interne Nox-Dateizuordnung
        if (File.Exists(raw))
        {
            string? appId = NoxFileAssociationRegistry.ResolveAppForPath(raw, associations);
            if (!string.IsNullOrEmpty(appId))
            {
                return new NoxRouteDecision(true, appId, raw, false, $"Interne Zuordnung: {Path.GetExtension(raw)} → {appId}.");
            }

            return new NoxRouteDecision(false, "windows-shell", raw, true, $"Keine interne Nox-Zuordnung für ‚{Path.GetExtension(raw)}‘ — Windows-Fallback erforderlich.");
        }

        // 5. Bekannte Dateierweiterung auch ohne existierende Datei auflösen
        if (raw.StartsWith('.') && raw.Length <= 10)
        {
            string? byExt = NoxFileAssociationRegistry.ResolveAppForExtension(raw, associations);
            if (byExt is not null)
            {
                return new NoxRouteDecision(true, byExt, null, false, $"Dateityp {raw} → {byExt}.");
            }
        }

        return new NoxRouteDecision(false, "windows-shell", raw, true, "Kein natives Nox-Ziel — autorisierter Windows-Fallback.");
    }
}
