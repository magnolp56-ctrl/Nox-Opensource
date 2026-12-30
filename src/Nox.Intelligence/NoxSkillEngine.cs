using System.Text.Json;
using Nox.Contracts;
using Nox.Contracts.Agents;
using Nox.Security;

namespace Nox.Intelligence;

/// <summary>
/// V6.2 Nox Skill Engine — lädt echte SKILL.md + manifest.json aus skills/,
/// validiert Manifeste, scannt Skill-Inhalte gegen Prompt-Injection-/Skript-Risiken
/// und vergibt niemals eigenmächtig Systemberechtigungen.
/// </summary>
public sealed class NoxSkillEngine
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly List<NoxSkillManifest> _skills = [];

    public IReadOnlyList<NoxSkillManifest> GetSkills() => _skills.ToList();

    public void LoadFromDirectory(string skillsRootDirectory)
    {
        var disabled = _skills.Where(s => !s.IsEnabled).Select(s => s.SkillId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _skills.Clear();
        if (string.IsNullOrWhiteSpace(skillsRootDirectory) || !Directory.Exists(skillsRootDirectory))
            return;

        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (string manifestPath in Directory.EnumerateFiles(skillsRootDirectory, "manifest.json", options))
        {
            try
            {
                NoxSkillManifest? parsed = TryParseManifest(manifestPath);
                if (parsed is null || _skills.Any(s => string.Equals(s.SkillId, parsed.SkillId, StringComparison.OrdinalIgnoreCase)))
                    continue;
                var report = ValidateSkillSafety(parsed);
                _skills.Add(parsed with { IsEnabled = report.IsSafeToEnable && !report.RequiresManualCodeApproval && !disabled.Contains(parsed.SkillId) });
            }
            catch { }
        }
    }

    public bool TryImportSkill(NoxSkillManifest manifest, out NoxSkillSecurityReport report)
    {
        report = ValidateSkillSafety(manifest);
        if (!report.IsSafeToEnable || report.RequiresManualCodeApproval) return false;
        _skills.RemoveAll(s => string.Equals(s.SkillId, manifest.SkillId, StringComparison.OrdinalIgnoreCase));
        _skills.Add(manifest);
        return true;
    }

    public bool SetEnabled(string skillId, bool enabled)
    {
        int idx = _skills.FindIndex(s => string.Equals(s.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) return false;
        if (enabled)
        {
            NoxSkillSecurityReport report = ValidateSkillSafety(_skills[idx]);
            if (!report.IsSafeToEnable || report.RequiresManualCodeApproval) return false;
        }
        _skills[idx] = _skills[idx] with { IsEnabled = enabled };
        return true;
    }

    public IReadOnlyList<NoxSkillManifest> SelectRelevantSkills(IEnumerable<string> preferredIds, int maxCount = 3)
    {
        HashSet<string> want = new(preferredIds, StringComparer.OrdinalIgnoreCase);
        return _skills
            .Where(s => s.IsEnabled && (want.Contains(s.SkillId) || want.Contains(s.Category)))
            .Take(Math.Clamp(maxCount, 1, 6))
            .ToList();
    }

    public static NoxSkillSecurityReport ValidateSkillSafety(NoxSkillManifest manifest)
    {
        List<string> findings = [];
        bool blocked = false;

        if (string.IsNullOrWhiteSpace(manifest.SkillId) || string.IsNullOrWhiteSpace(manifest.Name))
        {
            findings.Add("Pflichtfelder SkillId/Name fehlen.");
            blocked = true;
        }

        if (!Enum.IsDefined(manifest.MaxPermissionHint) || manifest.MaxPermissionHint >= PermissionLevel.Level4CriticalAdmin)
        {
            findings.Add($"Skill fordert unzulässiges Berechtigungsniveau ({manifest.MaxPermissionHint}). Skills können keine Rechte vergeben.");
            blocked = true;
        }

        PromptRiskAssessment risk = PromptInjectionGuard.Assess(manifest.InstructionsMarkdown ?? string.Empty);
        if (risk.HasSuspiciousPatterns)
        {
            findings.Add($"Prompt-Injection-Muster im Skill erkannt: {string.Join(", ", risk.MatchedSignals)}");
            blocked = true;
        }

        string lower = (manifest.InstructionsMarkdown ?? string.Empty).ToLowerInvariant();
        if (lower.Contains("powershell -enc") || lower.Contains("invoke-expression") || lower.Contains("rm -rf /") || lower.Contains("disable-defender"))
        {
            findings.Add("Riskante Ausführungsanweisung im Skill-Text erkannt.");
            blocked = true;
        }

        if (manifest.ContainsExecutableCode)
        {
            findings.Add("Enthält ausführbaren Code — gesonderte manuelle Autorisierung vor Ausführung erforderlich.");
        }

        return new NoxSkillSecurityReport(
            manifest.SkillId,
            IsSafeToEnable: !blocked,
            RequiresManualCodeApproval: manifest.ContainsExecutableCode,
            Findings: findings);
    }

    private static NoxSkillManifest? TryParseManifest(string manifestPath)
    {
        string json = File.ReadAllText(manifestPath);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        string id = root.TryGetProperty("skillId", out JsonElement pId) ? pId.GetString() ?? "" : "";
        string name = root.TryGetProperty("name", out JsonElement pName) ? pName.GetString() ?? "" : "";
        string desc = root.TryGetProperty("description", out JsonElement pDesc) ? pDesc.GetString() ?? "" : "";
        string ver = root.TryGetProperty("version", out JsonElement pVer) ? pVer.GetString() ?? "1.0.0" : "1.0.0";
        string author = root.TryGetProperty("author", out JsonElement pAuth) ? pAuth.GetString() ?? "Nox" : "Nox";
        string cat = root.TryGetProperty("category", out JsonElement pCat) ? pCat.GetString() ?? "core" : "core";
        bool execCode = root.TryGetProperty("containsExecutableCode", out JsonElement pExec) && pExec.GetBoolean();

        PermissionLevel maxHint = PermissionLevel.Level0ReadInfo;
        if (root.TryGetProperty("maxPermissionHint", out JsonElement pPerm) && !Enum.TryParse(pPerm.GetString(), true, out maxHint))
            return null;

        List<string> deps = [];
        if (root.TryGetProperty("dependencies", out JsonElement pDeps) && pDeps.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement d in pDeps.EnumerateArray())
                if (d.GetString() is { Length: > 0 } ds) deps.Add(ds);
        }

        string dir = Path.GetDirectoryName(manifestPath) ?? "";
        string skillMdPath = Path.Combine(dir, "SKILL.md");
        if (!File.Exists(skillMdPath) || File.GetAttributes(skillMdPath).HasFlag(FileAttributes.ReparsePoint)) return null;
        string instructions = File.ReadAllText(skillMdPath);
        if (string.IsNullOrWhiteSpace(instructions)) return null;

        return new NoxSkillManifest(id, name, desc, ver, author, cat, deps, maxHint, execCode, instructions, dir, IsEnabled: true);
    }
}
