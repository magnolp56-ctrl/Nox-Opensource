namespace Nox.Core;

/// <summary>
/// Leichtgewichtige Lokalisierung (Standard: Deutsch, sekundär: Englisch).
/// </summary>
public static class NoxLocalization
{
    private static readonly Dictionary<string, (string De, string En)> Strings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BackToWindows"] = ("Zurück zu Windows", "Return to Windows"),
        ["Home"] = ("Desktop", "Desktop"),
        ["Launcher"] = ("Launcher", "Launcher"),
        ["Intelligence"] = ("Nox KI", "Nox AI"),
        ["ControlCenter"] = ("Kontrollzentrum", "Control Center"),
        ["Memory"] = ("Gedächtnis", "Memory"),
        ["Settings"] = ("Einstellungen", "Settings"),
        ["SearchPlaceholder"] = ("Apps, Befehle oder Nox-Ansichten suchen …", "Search apps, commands, or Nox views …"),
        ["GreetingMorning"] = ("Guten Morgen", "Good morning"),
        ["GreetingDay"] = ("Guten Tag", "Good afternoon"),
        ["GreetingEvening"] = ("Guten Abend", "Good evening"),
        ["GreetingNight"] = ("Gute Nacht", "Good night"),
        ["OfflineReady"] = ("Lokal bereit (kein API-Schlüssel erforderlich)", "Ready locally (no API key required)"),
        ["AutostartWarning"] = ("Autostart ist während der Testphase standardmäßig deaktiviert.", "Autostart is disabled by default during testing.")
    };

    public static string Get(string key, string language)
    {
        bool isEn = language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        if (Strings.TryGetValue(key, out (string De, string En) pair))
        {
            return isEn ? pair.En : pair.De;
        }

        return key;
    }

    public static string GetGreeting(DateTime localTime, string language)
    {
        string key = localTime.Hour switch
        {
            >= 5 and < 11 => "GreetingMorning",
            >= 11 and < 18 => "GreetingDay",
            >= 18 and < 23 => "GreetingEvening",
            _ => "GreetingNight"
        };
        return Get(key, language);
    }
}
