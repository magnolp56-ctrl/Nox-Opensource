using Nox.Contracts;
using Nox.Contracts.Agents;

namespace Nox.Intelligence;

/// <summary>
/// V6.2 Alle 12 spezialisierten Agentenprofile + deterministisches Agent-Routing.
/// Agentenprofile sind spezialisierte Konfigurationen (KEINE erfundenen eigenen KI-Modelle)
/// und nutzen stets dieselbe zentrale Permission-Broker-Architektur.
/// </summary>
public static class NoxAgentProfiles
{
    public static IReadOnlyList<NoxAgentProfile> All { get; } =
    [
        new("agent.coding", "Nox Advanced Coding", NoxAgentSpecialization.AdvancedCoding,
            "Softwareentwicklung, C#/.NET, Python, JS/TS, Lua/Luau, Roblox, Debugging, Refactoring & Tests.",
            "Präziser, wartbarer, sicherer Code mit Fokus auf Build-/Test-Verifikation.",
            PermissionLevel.Level2AuthorizedFileOrApp, ["advanced-coding", "master-task-protocol"],
            ["analyze_project_folder", "search_authorized_files", "read_error_logs", "diagnose_nox"]),

        new("agent.research", "Nox Research", NoxAgentSpecialization.Research,
            "Technische und wissenschaftliche Recherche, Quellenvergleich & Faktenprüfung.",
            "Belegte Primärquellen; fehlende Websuche-APIs werden ehrlich gemeldet.",
            PermissionLevel.Level0ReadInfo, ["research", "master-task-protocol"],
            ["search_memory", "search_authorized_files"]),

        new("agent.security", "Nox Security", NoxAgentSpecialization.Security,
            "Defensive Sicherheitsanalyse, Code-Audits, Threat Modeling & Berechtigungsprüfung.",
            "Ausschließlich autorisierte Umgebungen; Zero-Trust gegenüber unbestätigten Eingaben.",
            PermissionLevel.Level0ReadInfo, ["security", "master-task-protocol"],
            ["read_error_logs", "diagnose_nox", "analyze_project_folder"]),

        new("agent.business", "Nox Business", NoxAgentSpecialization.Business,
            "Geschäftsmodelle, Produktstrategie, Markt-/Kostenanalyse & Projektplanung.",
            "Klare Annahmen, strukturierte Optionen, keine erfundenen Marktdaten.",
            PermissionLevel.Level0ReadInfo, ["master-task-protocol"],
            ["search_memory"]),

        new("agent.data", "Nox Data", NoxAgentSpecialization.Data,
            "Datenanalyse, Statistik, Tabellen, Datenbanken & Datenbereinigung.",
            "Reproduzierbare Berechnungen, eindeutige Datentypen & Qualitätsprüfung.",
            PermissionLevel.Level0ReadInfo, ["master-task-protocol"],
            ["search_authorized_files", "search_memory"]),

        new("agent.creative", "Nox Creative", NoxAgentSpecialization.Creative,
            "UI/UX, Designsysteme, Produktdesign, Game Design & Konzepte.",
            "Konsistent zur Nox-Designsprache (Obsidian, Electric Blue, Cyan, dezentes Violett).",
            PermissionLevel.Level0ReadInfo, ["master-task-protocol"],
            ["search_memory"]),

        new("agent.devops", "Nox DevOps", NoxAgentSpecialization.DevOps,
            "Git, Build-Systeme, CI/CD, Monitoring & Recovery-Planung.",
            "Reproduzierbare Builds, saubere Checkpoints, keine destruktiven Automatismen.",
            PermissionLevel.Level2AuthorizedFileOrApp, ["system-engineering", "master-task-protocol"],
            ["analyze_project_folder", "diagnose_nox", "read_error_logs"]),

        new("agent.productivity", "Nox Productivity", NoxAgentSpecialization.Productivity,
            "Aufgabenverwaltung, Dokumente, Erinnerungen & Arbeitsabläufe.",
            "Strukturierte Ergebnisse, klare Prioritäten & Fristen.",
            PermissionLevel.Level1SafeLocal, ["master-task-protocol"],
            ["search_memory", "get_current_time"]),

        new("agent.qa", "Nox Quality Assurance", NoxAgentSpecialization.QualityAssurance,
            "Testplanung, Unit-/Integrations-/Regressionstests & Qualitätskontrolle.",
            "Echte Nachweise statt Vermutungen: PASSED / FAILED / BLOCKED / NOT TESTED.",
            PermissionLevel.Level1SafeLocal, ["advanced-coding", "master-task-protocol"],
            ["analyze_project_folder", "read_error_logs", "diagnose_nox"]),

        new("agent.system", "Nox System Engineer", NoxAgentSpecialization.SystemEngineer,
            "Windows-Systeminformationen, Diagnose, Ressourcenanalyse & sichere Integration.",
            "Nur dokumentierte Windows-APIs; keine Manipulation an Kernel/Defender/Update/UAC.",
            PermissionLevel.Level0ReadInfo, ["system-engineering", "master-task-protocol"],
            ["get_system_status", "get_running_processes", "analyze_resources", "diagnose_nox", "read_error_logs"]),

        new("agent.architect", "Nox Architect", NoxAgentSpecialization.Architect,
            "Softwarearchitektur, Schnittstellen, Datenmodelle & Skalierbarkeit.",
            "Modulare, wartbare Grenzen ohne unnötige Komplexität.",
            PermissionLevel.Level0ReadInfo, ["advanced-coding", "master-task-protocol"],
            ["analyze_project_folder", "search_memory"], AllowsParallelSubtasks: true),

        new("agent.general", "Nox General Intelligence", NoxAgentSpecialization.GeneralIntelligence,
            "Allgemeine Fragen, Koordination & interdisziplinäre Unterstützung.",
            "Sachlich, präzise, lokal-first und sicherheitsbewusst.",
            PermissionLevel.Level0ReadInfo, ["master-task-protocol"],
            ["get_current_time", "get_system_status", "search_memory", "search_installed_apps"])
    ];

    public static NoxAgentProfile GetById(string agentId) =>
        All.FirstOrDefault(a => string.Equals(a.AgentId, agentId, StringComparison.OrdinalIgnoreCase)) ?? All[^1];

    public static (NoxAgentProfile Primary, IReadOnlyList<NoxAgentProfile> SupportTeam, string Reason) Route(string goal, bool allowMultiAgent = true)
    {
        string lower = (goal ?? string.Empty).ToLowerInvariant();

        if (ContainsAny(lower, "sicherheit", "security", "audit", "schwachstelle", "threat", "injection", "cve", "berechtigung"))
            return (GetById("agent.security"), [], "Sicherheits-/Audit-Aufgabe erkannt → Nox Security.");

        if (ContainsAny(lower, "neue anwendung", "komplette app", "system entwickeln", "architektur") && allowMultiAgent)
            return (
                GetById("agent.architect"),
                [GetById("agent.coding"), GetById("agent.security"), GetById("agent.qa")],
                "Komplexe Entwicklungsaufgabe erkannt → Team: Architect + Coding + Security + QA (begrenzte Parallelität).");

        if (ContainsAny(lower, "code", "c#", "python", "typescript", "javascript", "luau", "roblox", "debug", "refactor", "bug", "kompilier", "implement", "entwicklungsprojekt", "fehlerlog", "projekt analysier", "analysiere mein projekt"))
            return (GetById("agent.coding"), [], "Programmieraufgabe erkannt → Nox Advanced Coding.");

        if (ContainsAny(lower, "recherch", "quelle", "vergleich", "studie", "dokumentation", "marktanalyse"))
            return (GetById("agent.research"), [], "Rechercheaufgabe erkannt → Nox Research.");

        if (ContainsAny(lower, "cpu", "ram", "gpu", "windows", "prozess", "diagnos", "system", "leistung", "laptop", "speicher"))
            return (GetById("agent.system"), [], "System-/Diagnoseaufgabe erkannt → Nox System Engineer.");

        if (ContainsAny(lower, "test", "qa", "regression", "abnahme", "verifizier"))
            return (GetById("agent.qa"), [], "Qualitätssicherungsaufgabe erkannt → Nox Quality Assurance.");

        if (ContainsAny(lower, "git", "build", "ci/cd", "pipeline", "deploy", "docker", "recovery"))
            return (GetById("agent.devops"), [], "DevOps-/Build-Aufgabe erkannt → Nox DevOps.");

        if (ContainsAny(lower, "ui", "ux", "design", "layout", "theme", "wallpaper", "game design"))
            return (GetById("agent.creative"), [], "Design-/Kreativaufgabe erkannt → Nox Creative.");

        if (ContainsAny(lower, "geschäft", "business", "preis", "monetarisier", "kosten", "strategie", "marketing"))
            return (GetById("agent.business"), [], "Business-/Strategieaufgabe erkannt → Nox Business.");

        if (ContainsAny(lower, "daten", "statistik", "csv", "sql", "tabelle", "diagramm", "datenbank"))
            return (GetById("agent.data"), [], "Datenaufgabe erkannt → Nox Data.");

        if (ContainsAny(lower, "aufgabe", "erinnerung", "termin", "kalender", "organisier", "plan"))
            return (GetById("agent.productivity"), [], "Produktivitäts-/Planungsaufgabe erkannt → Nox Productivity.");

        return (GetById("agent.general"), [], "Allgemeine Anfrage → Nox General Intelligence.");
    }

    private static bool ContainsAny(string text, params string[] terms) =>
        terms.Any(t => text.Contains(t, StringComparison.Ordinal));
}
