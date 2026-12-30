using System.Text;
using Nox.ApiHub;
using Nox.Contracts;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Memory;
using Nox.Contracts.Sdk;
using Nox.Core;
using Nox.Security;

namespace Nox.Intelligence;

/// <summary>
/// Orchestriert den zentralen Nox-Assistenten:
/// - Prompt-Injection-Prüfung
/// - Lokales Gedächtnis (nur wenn aktiviert)
/// - Provider-Auswahl & Streaming mit Fallback
/// - Transparenter lokaler Diagnosemodus ohne API-Zwang
/// </summary>
public sealed class NoxAssistantService
{
    private readonly AiProviderHub _providerHub;
    private readonly NoxToolRegistry _toolRegistry;
    private readonly IMemoryStore _memoryStore;
    public NoxCapabilityRegistry CapabilityRegistry { get; } = new();

    public NoxAssistantService(
        AiProviderHub providerHub,
        NoxToolRegistry toolRegistry,
        IMemoryStore memoryStore)
    {
        _providerHub = providerHub ?? throw new ArgumentNullException(nameof(providerHub));
        _toolRegistry = toolRegistry ?? throw new ArgumentNullException(nameof(toolRegistry));
        _memoryStore = memoryStore ?? throw new ArgumentNullException(nameof(memoryStore));
    }

    public async Task<AssistantTurnResult> AskAsync(
        string userMessage,
        IReadOnlyList<ChatMessage> history,
        NoxSettingsModel settings,
        Action<string>? onStreamDelta = null,
        bool isUntrustedOrigin = false,
        string untrustedSourceLabel = "external",
        CancellationToken cancellationToken = default) =>
        await AskAsync(userMessage, history, settings, onStreamDelta, isUntrustedOrigin, untrustedSourceLabel, isTemporaryChat: settings.TemporaryChatDefault, cancellationToken).ConfigureAwait(false);

    public async Task<AssistantTurnResult> AskAsync(
        string userMessage,
        IReadOnlyList<ChatMessage> history,
        NoxSettingsModel settings,
        Action<string>? onStreamDelta,
        bool isUntrustedOrigin,
        string untrustedSourceLabel,
        bool isTemporaryChat,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userMessage);
        PromptRiskAssessment risk = PromptInjectionGuard.Assess(userMessage);
        List<AiToolResult> toolResults = [];

        if (risk.HasSuspiciousPatterns)
        {
            string warning = $"Sicherheitshinweis: Die Eingabe enthält verdächtige Muster ({string.Join(", ", risk.MatchedSignals)}). Sicherheitsgrenzen bleiben vollständig aktiv; es werden keine privilegierten Aktionen ausgeführt.";
            onStreamDelta?.Invoke(warning);
            return new AssistantTurnResult(warning, "nox-security", "guard-v1", true, [], 0, 0, "Prompt-Injection-Schutz ausgelöst.");
        }

        string effectiveUserMessage = isUntrustedOrigin
            ? PromptInjectionGuard.WrapUntrustedContent(untrustedSourceLabel, userMessage)
            : userMessage;

        string memorySnippet = string.Empty;
        if (settings.MemoryEnabled && !isTemporaryChat)
        {
            IReadOnlyList<MemoryItem> memories = await _memoryStore.GetMemoriesAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            IReadOnlyList<MemoryItem> relevant = NoxMemoryIntelligence.RetrieveRelevant(memories, userMessage, settings.ActiveProjectId, maxResults: 6);
            memorySnippet = NoxMemoryIntelligence.BuildMemoryPromptBlock(relevant);
        }

        NoxIdentitySnapshot identity = NoxIdentityCore.BuildSnapshot(
            settings,
            CapabilityRegistry,
            registeredApps: [],
            registeredTools: _toolRegistry.GetDefinitions().Select(t => t.Name).ToList());
        string identityBlock = NoxIdentityCore.BuildIdentitySystemBlock(identity);
        string personalityBlock = NoxPersonalityEngine.BuildSystemInstructions(
            settings.PersonalityConfig with { Profile = settings.PersonalityProfile, Language = settings.Language });

        string systemPrompt = $"""
            {identityBlock}

            {personalityBlock}

            Zusätzliche Vorgabe: {settings.AssistantPersonality}
            Sicherheitsregeln: Keine unerlaubten Systemeingriffe, keine erfundenen Hardwarewerte, keine Umgehung von UAC/Defender/Updates.
            {memorySnippet}
            """;

        IReadOnlyList<AiProviderConfig> candidates = _providerHub.ResolveCandidateProviders(
            settings.Providers,
            settings.ActiveProviderId,
            settings.PrivacyMode,
            settings.NetworkMode,
            settings.AiDailyTokenLimit,
            settings.AiDailyCostLimitUsd);

        NoxRoutingDecision routing = NoxModelEngine.SelectProvider(userMessage, settings, candidates, isUntrustedOrigin);
        NoxModelProfileSpec profileSpec = NoxModelEngine.GetSpec(routing.EffectiveProfile);
        List<AiProviderConfig> orderedCandidates = routing.SelectedProvider is not null
            ? [routing.SelectedProvider, .. candidates.Where(c => !string.Equals(c.Id, routing.SelectedProvider.Id, StringComparison.OrdinalIgnoreCase))]
            : [];

        string? lastError = null;
        foreach (AiProviderConfig provider in orderedCandidates)
        {
            string model = !string.IsNullOrWhiteSpace(settings.ActiveModel) &&
                           string.Equals(provider.Id, settings.ActiveProviderId, StringComparison.OrdinalIgnoreCase)
                ? settings.ActiveModel
                : provider.DefaultModel;

            if (string.IsNullOrWhiteSpace(model))
            {
                lastError = $"{provider.DisplayName}: Kein Modell ausgewählt.";
                continue;
            }

            IAiProviderAdapter adapter = _providerHub.CreateAdapter(provider);
            List<ChatMessage> msgs = [.. history, new ChatMessage(ChatRole.User, effectiveUserMessage, DateTimeOffset.UtcNow)];
            var req = new ChatRequest(model, msgs, _toolRegistry.GetDefinitions(), Temperature: profileSpec.Temperature, SystemPrompt: systemPrompt, MaxTokens: Math.Min(provider.MaxTokens, profileSpec.MaxTokens), Stream: true);

            StringBuilder sb = new();
            int pt = 0, ct = 0;
            string? streamError = null;

            await foreach (ChatChunk chunk in adapter.StreamChatAsync(req, cancellationToken).ConfigureAwait(false))
            {
                if (!string.IsNullOrEmpty(chunk.ErrorMessage))
                {
                    streamError = chunk.ErrorMessage;
                    break;
                }

                if (!string.IsNullOrEmpty(chunk.DeltaText))
                {
                    sb.Append(chunk.DeltaText);
                    onStreamDelta?.Invoke(chunk.DeltaText);
                }

                if (chunk.PromptTokens.HasValue) pt = chunk.PromptTokens.Value;
                if (chunk.CompletionTokens.HasValue) ct = chunk.CompletionTokens.Value;
            }

            if (streamError is null && sb.Length > 0)
            {
                _providerHub.Usage.Record(new UsageRecord(provider.Id, model, pt, ct, 0m, DateTimeOffset.UtcNow));
                return new AssistantTurnResult(sb.ToString(), provider.Id, model, false, toolResults, pt, ct);
            }

            lastError = streamError ?? $"{provider.DisplayName}: Keine Antwort erhalten.";
        }

        // Kein externer/lokaler LLM-Server aktiv → transparenter lokaler Diagnosemodus!
        AssistantTurnResult offline = await BuildOfflineDiagnosticReplyAsync(
            userMessage,
            lastError,
            settings,
            toolResults,
            cancellationToken).ConfigureAwait(false);
        onStreamDelta?.Invoke(offline.ResponseText);
        return offline;
    }

    private async Task<AssistantTurnResult> BuildOfflineDiagnosticReplyAsync(
        string userMessage,
        string? providerNotice,
        NoxSettingsModel settings,
        List<AiToolResult> toolResults,
        CancellationToken cancellationToken)
    {
        string lower = userMessage.ToLowerInvariant();
        StringBuilder sb = new();

        if (lower.Contains("status") || lower.Contains("cpu") || lower.Contains("ram") || lower.Contains("gpu") || lower.Contains("hardware") || lower.Contains("akku") || lower.Contains("speicher"))
        {
            AiToolResult sys = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-sys", "get_system_status", "{}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(sys);
            sb.AppendLine("Lokaler Systemstatus (echte Messwerte):");
            sb.AppendLine(sys.Output);
        }
        else if (lower.Contains("prozess") || lower.Contains("process") || lower.Contains("läuft"))
        {
            AiToolResult procs = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-proc", "get_running_processes", "{}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(procs);
            sb.AppendLine("Aktivste laufende Prozesse (nach RAM):");
            sb.AppendLine(procs.Output);
        }
        else if (lower.Contains("ressource") || lower.Contains("analyse") || lower.Contains("langsam") || lower.Contains("verbrauch"))
        {
            AiToolResult res = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-res", "analyze_resources", "{}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(res);
            sb.AppendLine(res.Output);
        }
        else if (lower.Contains("log") || lower.Contains("fehlerprotokoll") || lower.Contains("error"))
        {
            AiToolResult logs = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-log", "read_error_logs", "{}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(logs);
            sb.AppendLine(logs.Output);
        }
        else if (lower.Contains("diagnos") || lower.Contains("gesund") || lower.Contains("modul"))
        {
            AiToolResult diag = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-diag", "diagnose_nox", "{}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(diag);
            sb.AppendLine(diag.Output);
        }
        else if (lower.Contains("datei") || lower.Contains("dokument") || lower.Contains("suche datei"))
        {
            AiToolResult files = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-files", "search_authorized_files", "{\"query\":\"\"}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(files);
            sb.AppendLine("Dateien in autorisierten Ordnern:");
            sb.AppendLine(files.Output);
        }
        else if (lower.Contains("projekt") || lower.Contains("ordner"))
        {
            AiToolResult proj = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-proj", "analyze_project_folder", "{}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(proj);
            sb.AppendLine(proj.Output);
        }
        else if (lower.Contains("zeit") || lower.Contains("uhr") || lower.Contains("datum") || lower.Contains("tag"))
        {
            AiToolResult time = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-time", "get_current_time", "{}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(time);
            sb.AppendLine($"Aktuelle lokale Zeit: {time.Output}");
        }
        else if (lower.Contains("app") || lower.Contains("programm") || lower.Contains("installiert"))
        {
            AiToolResult apps = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-apps", "search_installed_apps", "{}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(apps);
            sb.AppendLine("Auszug installierter Windows-Anwendungen:");
            sb.AppendLine(apps.Output);
        }
        else if (lower.Contains("gedächtnis") || lower.Contains("memory") || lower.Contains("gemerkt") || lower.Contains("notiz"))
        {
            AiToolResult mem = await _toolRegistry.ExecuteAsync(
                new AiToolCall("offline-mem", "search_memory", "{}"),
                PermissionLevel.Level0ReadInfo,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            toolResults.Add(mem);
            sb.AppendLine("Gespeicherte lokale Nox-Einträge:");
            sb.AppendLine(mem.Output);
        }
        else if (lower.Contains("sicher") || lower.Contains("zurück") || lower.Contains("recovery") || lower.Contains("notfall"))
        {
            sb.AppendLine("Nox-Sicherheitsmodell & Rückkehr zu Windows:");
            sb.AppendLine($"• Sichtbarer Button „Zurück zu Windows“ in der oberen Leiste.");
            sb.AppendLine($"• Notfall-Tastenkombination: {NoxConstants.EmergencyExitHotkeyDisplay}");
            sb.AppendLine("• System-Tray-Menü (rechts unten neben der Uhr).");
            sb.AppendLine("• Unabhängiges Werkzeug: Nox.Recovery.exe (ohne WinUI-3-Abhängigkeit).");
            sb.AppendLine("• Autostart ist standardmäßig deaktiviert; Windows bleibt unverändert.");
        }
        else
        {
            sb.AppendLine("Nox läuft aktuell im lokalen Diagnosemodus (kein aktives Sprachmodell verbunden).");
            sb.AppendLine();
            sb.AppendLine("Sofort lokal verfügbare Befehle:");
            sb.AppendLine("• „Systemstatus“ — echte CPU-, GPU-, RAM-, Speicher- und Akkuwerte");
            sb.AppendLine("• „Ressourcenanalyse“ — Engpässe & Top-Verbraucher analysieren");
            sb.AppendLine("• „Laufende Prozesse“ — aktive Programme nach RAM-Bedarf");
            sb.AppendLine("• „Diagnose“ / „Fehlerprotokolle“ — Nox-Selbstcheck & bereinigte Logs");
            sb.AppendLine("• „Dateien suchen“ / „Projektordner“ — autorisierte Ordner prüfen");
            sb.AppendLine("• „Welche Uhrzeit ist es?“ — lokales Datum & Zeit");
            sb.AppendLine("• „Installierte Apps“ — Auszug aus dem Windows-App-Katalog");
            sb.AppendLine("• „Gedächtnis anzeigen“ — gespeicherte lokale Einträge");
            sb.AppendLine("• „Sicherheit / Recovery“ — Rückkehrwege zu Windows");
            sb.AppendLine();
            sb.AppendLine($"Datenschutzmodus: {settings.PrivacyMode} | Netzwerkmodus: {settings.NetworkMode}.");
            sb.AppendLine("Für freie KI-Antworten kannst du im API Hub rechts z. B. Ollama lokal verbinden oder einen Cloud-Anbieter mit API-Schlüssel im Windows-Schlüsselspeicher hinterlegen.");
        }

        if (!string.IsNullOrWhiteSpace(providerNotice))
        {
            sb.AppendLine();
            sb.Append($"Hinweis zum Provider: {providerNotice}");
        }

        return new AssistantTurnResult(
            ResponseText: sb.ToString().Trim(),
            ProviderId: "offline-diagnostic",
            Model: "nox-local-tools-v1",
            UsedOfflineFallback: true,
            ToolResults: toolResults,
            PromptTokens: 0,
            CompletionTokens: 0,
            Notice: providerNotice);
    }
}
