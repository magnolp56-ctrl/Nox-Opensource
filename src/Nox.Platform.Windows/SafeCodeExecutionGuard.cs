using System.Diagnostics;
using Nox.Contracts.Agents;

namespace Nox.Platform.Windows;

/// <summary>
/// V6.2 Safe Code Execution Guard &amp; Git-Lese-Helper für Coding-Arbeitsbereiche.
/// Erzwingt Pfadnormalisierung inkl. Symlink-/Reparse-Point-Schutz und strukturierte Argumente.
/// </summary>
public static class SafeCodeExecutionGuard
{
    private static readonly string[] ForbiddenCommandTokens =
    [
        "rm -rf", "format ", "diskpart", "bcdedit", "reg delete",
        "set-mppreference", "invoke-expression", "iex ", "powershell -enc",
        "net user", "sc delete", "shutdown /f"
    ];

    public static bool IsPathInsideAuthorizedRoot(string candidatePath, string authorizedRoot, out string reason)
    {
        reason = string.Empty;
        try
        {
            if (string.IsNullOrWhiteSpace(candidatePath) || string.IsNullOrWhiteSpace(authorizedRoot) ||
                candidatePath.Contains('\0') || authorizedRoot.Contains('\0'))
            {
                reason = "Ungültiger oder leerer Pfad.";
                return false;
            }

            string normalizedRoot = Path.GetFullPath(authorizedRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullRoot = normalizedRoot + Path.DirectorySeparatorChar;
            string fullCandidate = Path.GetFullPath(candidatePath);

            if (!fullCandidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(fullCandidate.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), normalizedRoot, StringComparison.OrdinalIgnoreCase))
            {
                reason = "Pfad liegt außerhalb des autorisierten Projektordners (Path-Traversal-Schutz).";
                return false;
            }

            // Alle existierenden Segmente zwischen Wurzelordner und Ziel auf Symlinks/Junctions prüfen.
            string? current = fullCandidate.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            while (!string.IsNullOrEmpty(current))
            {
                if (File.Exists(current) || Directory.Exists(current))
                {
                    FileAttributes attrs = File.GetAttributes(current);
                    if ((attrs & FileAttributes.ReparsePoint) != 0)
                    {
                        reason = "Symlink/Junction/Reparse Point blockiert (Sandbox-Grenze).";
                        return false;
                    }
                }

                if (string.Equals(current, normalizedRoot, StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                current = Path.GetDirectoryName(current);
            }

            return true;
        }
        catch (Exception ex)
        {
            reason = $"Pfadprüfung fehlgeschlagen: {ex.Message}";
            return false;
        }
    }

    public static bool IsCommandSafeToPreview(string commandText, out string riskReason)
    {
        string lower = (commandText ?? string.Empty).ToLowerInvariant();
        foreach (string token in ForbiddenCommandTokens)
        {
            if (lower.Contains(token, StringComparison.Ordinal))
            {
                riskReason = $"Blockiertes Befehlsmuster erkannt: ‚{token.Trim()}‘.";
                return false;
            }
        }
        riskReason = string.Empty;
        return true;
    }

    public static async Task<(bool Ok, string Output)> RunGitReadOnlyAsync(string authorizedRepoPath, string[] args, int timeoutSeconds = 10)
    {
        if (!Directory.Exists(authorizedRepoPath))
            return (false, "Autorisierter Projektordner nicht vorhanden.");

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 3, 30)));
        var psi = new ProcessStartInfo("git")
        {
            WorkingDirectory = authorizedRepoPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (string a in args) psi.ArgumentList.Add(a);

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null) return (false, "git konnte nicht gestartet werden.");
            string stdout = await proc.StandardOutput.ReadToEndAsync(cts.Token).ConfigureAwait(false);
            string stderr = await proc.StandardError.ReadToEndAsync(cts.Token).ConfigureAwait(false);
            await proc.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            string combined = string.IsNullOrWhiteSpace(stdout) ? stderr : stdout;
            return (proc.ExitCode == 0, combined.Length > 6000 ? combined[..6000] + "\n…" : combined);
        }
        catch (Exception ex)
        {
            return (false, $"Git-Fehler: {ex.Message}");
        }
    }
}
