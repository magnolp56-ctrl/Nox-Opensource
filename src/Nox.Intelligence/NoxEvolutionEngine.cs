using System.Security.Cryptography;
using Nox.Contracts;
using Nox.Contracts.Agents;
using Nox.Contracts.Platform;
using Nox.Core;

namespace Nox.Intelligence;

/// <summary>
/// V7.0 Nox Evolution Engine — rein kontrollierte Selbstanalyse, geschützte Sicherheitsgrenzen,
/// Evaluation Gates, Update-Integritätsprüfung &amp; einheitliche Control Plane.
/// Niemals automatische Selbstmodifikation oder Erweiterung eigener Sicherheitsgrenzen!
/// </summary>
public static class ProtectedSecurityBoundaries
{
    public static IReadOnlyList<string> ProtectedIdentifiers { get; } =
    [
        "PermissionBroker", "NoxMcpGateway", "NoxAgentSupervisor",
        "WindowsCredentialStore", "WindowsDpapiProtector", "Nox.Recovery",
        "NoxUpdateEngine", "PromptInjectionGuard", "SecretRedactor", "PathGuard"
    ];

    public static bool TouchesProtectedBoundary(string componentOrPath) =>
        ProtectedIdentifiers.Any(p => (componentOrPath ?? string.Empty).Contains(p, StringComparison.OrdinalIgnoreCase));
}

public sealed class NoxSelfAnalysisEngine : INoxEvolutionAnalyzer
{
    public string AnalyzerId => "nox.self-analysis.readonly-v1";

    public Task<IReadOnlyList<NoxEvolutionProposal>> AnalyzeReadOnlyAsync(string authorizedRepoPath, CancellationToken cancellationToken = default)
    {
        var detailed = AnalyzeDetailed(authorizedRepoPath, cancellationToken);
        IReadOnlyList<NoxEvolutionProposal> list = detailed.Select(d => new NoxEvolutionProposal(
            d.ProposalId,
            string.Join(", ", d.AffectedComponents),
            d.ProblemDescription,
            d.ProposedSolution,
            $"evolution/{d.ProposalId}",
            d.TouchesProtectedSecurityBoundary,
            RequiresUserApproval: true)).ToList();
        return Task.FromResult(list);
    }

    public static IReadOnlyList<NoxDetailedProposal> AnalyzeDetailed(string authorizedRepoPath, CancellationToken cancellationToken = default)
    {
        List<NoxDetailedProposal> proposals = [];
        if (string.IsNullOrWhiteSpace(authorizedRepoPath) || !Directory.Exists(authorizedRepoPath))
            return proposals;

        int csFiles = 0;
        int csprojFiles = 0;
        List<string> markedFiles = [];
        foreach (var file in NoxPaths.EnumerateSourceFiles(authorizedRepoPath, cancellationToken))
        {
            if (file.Extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase))
            {
                csprojFiles++;
                continue;
            }
            csFiles++;
            if (file.Length > 2 * 1024 * 1024) continue;
            foreach (string line in File.ReadLines(file.FullName))
            {
                cancellationToken.ThrowIfCancellationRequested();
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (comment < 0) continue;
                string text = line[(comment + 2)..].TrimStart();
                if (text.StartsWith("TODO:", StringComparison.OrdinalIgnoreCase) || text.StartsWith("FIXME:", StringComparison.OrdinalIgnoreCase))
                {
                    markedFiles.Add(Path.GetRelativePath(authorizedRepoPath, file.FullName));
                    break;
                }
            }
        }

        if (markedFiles.Count > 0)
        {
            proposals.Add(new NoxDetailedProposal(
                "evo.todos", "Offene TODO-/FIXME-Markierungen bereinigen", NoxProposalPriority.P3Low,
                $"{markedFiles.Count} Quellcodedatei(en) enthalten TODO-/FIXME-Markierungen.",
                markedFiles, $"Dateiscan über {csFiles} .cs-Dateien in {csprojFiles} Projekten.",
                "Markierungen prüfen und in umsetzbare Aufgaben oder Tests überführen.",
                "Bessere Wartbarkeit und geringere technische Schulden.", "Niedrig.",
                "dotnet test Nox.sln -c Release -p:Platform=x64", "git revert", false));
        }

        proposals.Add(new NoxDetailedProposal(
            "evo.code-analysis", "Optionale CA*-Code-Analysis-Hinweise reduzieren", NoxProposalPriority.P2Medium,
            "Im Buildprotokoll nach CA1001, CA1826, CA1859 und CA1305 suchen. Der Dateiscan führt keinen Build aus.",
            ["Nox.Desktop", "Nox.Intelligence", "Nox.Platform.Windows"],
            $"Repo enthält {csprojFiles} Projekte / {csFiles} Quellcodedateien (ohne bin/obj).",
            "IDisposable sauber ergänzen und IFormatProvider/indizierte Zugriffe verwenden.",
            "Noch sauberere Release-Builds und geringere GC-/Disposable-Risiken.", "Niedrig.",
            "dotnet build Nox.sln -c Release -p:Platform=x64", "git revert", false));

        proposals.Add(new NoxDetailedProposal(
            "evo.mcp-remote-auth", "Remote-MCP-OAuth-/TLS-Verifizierung vorbereiten", NoxProposalPriority.P2Medium,
            "V7.0 unterstützt standardmäßig ausschließlich lokale StdIO-MCP-Server.",
            ["NoxMcpGateway", "McpStdioClient"],
            "Architektur-Policy: Keine ungeschützten Remote-MCP-Endpunkte.",
            "OAuth-2.1-/PKCE-/Origin-/SSRF-Schutz für spätere Remote-Integration ergänzen.",
            "Sichere Anbindung externer Dienste.", "Hoch — berührt geschützte Sicherheitsgrenze!",
            "MCP Security Acceptance Tests (20 Szenarien)", "Deaktivieren & Fallback auf StdIO",
            TouchesProtectedSecurityBoundary: true));

        proposals.Add(new NoxDetailedProposal(
            "evo.wakeword-local", "Optionale lokale Wake-Word-Engine evaluieren", NoxProposalPriority.P3Low,
            "Aktuell ist nur Push-to-Talk verfügbar (LocalWakeWordEngine = UnavailableNoLocalEngine).",
            ["WindowsVoiceService"],
            "Bewusster Verzicht auf dauerhafte Cloud-/Hintergrund-Mikrofonaufnahme.",
            "Ressourcenschonende Offline-Engine (z. B. Porcupine/OpenWakeWord) mit Lizenzprüfung evaluieren.",
            "Freihändige lokale Aktivierung bei niedrigem RAM-Bedarf.", "Mittel (Datenschutz/CPU).",
            "RAM-/CPU-Vergleich + Fehlaktivierungs-Test", "Toggle AUS (Push-to-Talk behalten)", false));

        return proposals;
    }
}

public static class NoxEvaluationEngine
{
    public static NoxEvaluationReport EvaluateCandidate(NoxEvaluationSnapshot baseline, NoxEvaluationSnapshot candidate)
    {
        List<string> gates = [];
        bool gBuild = candidate.BuildErrors == 0;
        gates.Add($"Gate B (Build): {(gBuild ? "PASSED" : "FAILED")} ({candidate.BuildErrors} Fehler, {candidate.BuildWarnings} Warn.)");

        bool gTests = candidate.TestsTotal > 0 && candidate.TestsPassed == candidate.TestsTotal && candidate.TestsPassed >= baseline.TestsPassed;
        gates.Add($"Gate C/E (Regression Tests): {(gTests ? "PASSED" : "FAILED")} ({candidate.TestsPassed}/{candidate.TestsTotal} vs. Baseline {baseline.TestsPassed}/{baseline.TestsTotal})");

        bool gSec = candidate.SecurityFindingsCount <= baseline.SecurityFindingsCount;
        gates.Add($"Gate D (Security): {(gSec ? "PASSED" : "FAILED")} ({candidate.SecurityFindingsCount} Befunde vs. Baseline {baseline.SecurityFindingsCount})");

        double ramDelta = candidate.WorkingSetMb - baseline.WorkingSetMb;
        bool gPerf = ramDelta <= 35.0 && candidate.IdleCpuPercent <= 2.0;
        gates.Add($"Gate F (Performance): {(gPerf ? "PASSED" : "FAILED")} (WS {candidate.WorkingSetMb:0.1} MB [{(ramDelta >= 0 ? "+" : "")}{ramDelta:0.1} MB], CPU {candidate.IdleCpuPercent:0.2}%)");

        bool allOk = gBuild && gTests && gSec && gPerf;
        return new NoxEvaluationReport(allOk, gates, allOk ? "Alle objektiven Gates bestanden — bereit für Benutzerreview." : "Mindestens ein kritisches Gate fehlgeschlagen — Übernahme blockiert.");
    }
}

public static class NoxUpdateEngine
{
    public static string ComputeFileSha256(string filePath)
    {
        using FileStream fs = File.OpenRead(filePath);
        return Convert.ToHexString(SHA256.HashData(fs));
    }

    public static (bool Allowed, string Reason) ValidateCandidate(NoxUpdateCandidate candidate, NoxReleaseChannel activeChannel)
    {
        if (candidate.Channel > activeChannel)
            return (false, $"Kanal-Schutz: ‚{candidate.Channel}‘ darf nicht automatisch in Kanal ‚{activeChannel}‘ installiert werden.");

        if (!candidate.UserApproved)
            return (false, "Keine ausdrückliche Benutzerfreigabe für diesen Update-Kandidaten.");

        if (string.IsNullOrWhiteSpace(candidate.ArtifactPath) || !File.Exists(candidate.ArtifactPath))
            return (false, "Update-Artefakt nicht gefunden.");

        string actualHash = ComputeFileSha256(candidate.ArtifactPath);
        if (!string.Equals(actualHash, candidate.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
            return (false, "Integritätsfehler: SHA-256 stimmt nicht überein!");

        string sigNote = candidate.HasTrustedAuthenticodeSignature
            ? "Vertrauenswürdige Code-Signatur geprüft."
            : "Hinweis: Nur SHA-256 geprüft — keine Authenticode-Signatur vorhanden (Release-Einschränkung!).";

        return (true, $"Kandidat v{candidate.Version} validiert. {sigNote}");
    }
}

public static class NoxAutonomyPolicy
{
    public static bool CanProceed(NoxAutonomyLevel level, NoxEvolutionStage targetStage, bool touchesProtectedBoundary, bool userApproved)
    {
        if (touchesProtectedBoundary && !userApproved) return false;
        return targetStage switch
        {
            NoxEvolutionStage.Observe => level >= NoxAutonomyLevel.Level1Observe,
            NoxEvolutionStage.Diagnose or NoxEvolutionStage.Propose => level >= NoxAutonomyLevel.Level2Recommend,
            NoxEvolutionStage.Isolate or NoxEvolutionStage.Implement => level >= NoxAutonomyLevel.Level3Prepare,
            NoxEvolutionStage.Build or NoxEvolutionStage.Test or NoxEvolutionStage.Evaluate => level >= NoxAutonomyLevel.Level4Validate,
            NoxEvolutionStage.Deploy => level == NoxAutonomyLevel.Level5ApprovedDeployment && userApproved,
            _ => true
        };
    }
}

public sealed class NoxControlPlane
{
    private readonly NoxAgentSupervisor _supervisor;
    private readonly NoxMcpGateway _mcpGateway;

    public NoxAutonomyLevel AutonomyLevel { get; set; } = NoxAutonomyLevel.Level2Recommend;
    public NoxReleaseChannel ReleaseChannel { get; set; } = NoxReleaseChannel.Stable;
    public bool EmergencyStopActive => _supervisor.IsGloballyStopped || _mcpGateway.EmergencyStopActive;

    public NoxControlPlane(NoxAgentSupervisor supervisor, NoxMcpGateway mcpGateway)
    {
        _supervisor = supervisor;
        _mcpGateway = mcpGateway;
    }

    public void TriggerEmergencyStop()
    {
        _supervisor.StopAllAgents();
        _mcpGateway.SetEmergencyStop(true);
    }

    public void ResetEmergencyStop()
    {
        _supervisor.ResetGlobalStop();
        _mcpGateway.SetEmergencyStop(false);
    }
}
