using System.Text.Json;
using Nox.Contracts.Sdk;

namespace Nox.Core;

public sealed record NoxSearchCandidate(string Group, string Title, string Subtitle, string Keywords);

/// <summary>
/// Schnelle Fuzzy- & Token-Suchmaschine für Nox Universal Search und Command Palette
/// (unterstützt deutsche und englische Aliase ohne Festplatten-Vollscans).
/// </summary>
public static class NoxSearchEngine
{
    public static int Score(string query, string title, string subtitle = "", string keywords = "")
    {
        string q = (query ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(q)) return 10;

        string t = (title ?? string.Empty).ToLowerInvariant();
        string s = (subtitle ?? string.Empty).ToLowerInvariant();
        string k = (keywords ?? string.Empty).ToLowerInvariant();

        if (t == q) return 1000;
        if (t.StartsWith(q, StringComparison.Ordinal)) return 850 - Math.Min(t.Length, 40);
        if (t.Contains(q, StringComparison.Ordinal)) return 700 - Math.Min(t.IndexOf(q, StringComparison.Ordinal), 50);
        if (k.Contains(q, StringComparison.Ordinal)) return 620;
        if (s.Contains(q, StringComparison.Ordinal)) return 520;

        // Multi-Token-Treffer
        string[] tokens = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length > 1 && tokens.All(tok => t.Contains(tok, StringComparison.Ordinal) || k.Contains(tok, StringComparison.Ordinal) || s.Contains(tok, StringComparison.Ordinal)))
        {
            return 580;
        }

        // Subsequence-Fuzzy-Treffer auf Titel (z. B. "nxs" → "Nox Settings", "trm" → "Nox Terminal")
        int qi = 0;
        int streak = 0;
        int bonus = 0;
        for (int ti = 0; ti < t.Length && qi < q.Length; ti++)
        {
            if (t[ti] == q[qi])
            {
                qi++;
                streak++;
                bonus += streak * 6;
            }
            else
            {
                streak = 0;
            }
        }

        return qi == q.Length ? 220 + bonus : 0;
    }

    public static string GetBilingualKeywords(string appId) => appId.ToLowerInvariant() switch
    {
        "home" => "home hub dashboard start übersicht overview",
        "explorer" => "explorer dateien files ordner folders laufwerk drive",
        "launcher" => "launcher apps programme startmenü applications",
        "browser" => "browser web internet surf webview2",
        "terminal" => "terminal shell powershell cmd console konsole bash wsl",
        "intelligence" => "ki ai assistant chat prompt api hub ollama gemini openai",
        "monitor" => "monitor taskmgr taskmanager leistung performance cpu ram gpu prozesse",
        "gaming" => "gaming spiel game roblox fps profil",
        "notes" => "notes notizen markdown text editor md txt",
        "calculator" => "rechner calculator calc mathe einheiten units",
        "gallery" => "galerie gallery bilder fotos photos images png jpg",
        "appmanager" => "appmanager programme software installieren deinstallieren apps",
        "diagnostics" => "diagnose diagnostics logs fehler crash recovery netzwerk",
        "memory" => "gedächtnis memory audit datenbank sqlite",
        "settings" => "settings einstellungen config system personalisierung theme wallpaper tastenkürzel",
        _ => string.Empty
    };
}
