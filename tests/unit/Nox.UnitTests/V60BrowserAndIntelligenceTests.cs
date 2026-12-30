using Nox.ApiHub;
using Nox.Browser;
using Nox.Contracts;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Sdk;
using Nox.Contracts.Security;
using Nox.Core;
using Nox.Intelligence;
using Nox.Security;
using Xunit;

namespace Nox.UnitTests;

public sealed class V60BrowserAndIntelligenceTests
{
    [Fact]
    public void BrowserSessionManagerProtectsPrivateTabsStripsTrackersAndReopensClosed()
    {
        var mgr = new BrowserSessionManager();

        // Tracking-Parameter werden entfernt
        string cleaned = BrowserSessionManager.StripTrackingParameters("https://example.com/page?id=42&utm_source=ads&fbclid=abc&gclid=xyz");
        Assert.Equal("https://example.com/page?id=42", cleaned);

        // Private Tabs schreiben KEINEN Verlauf und blockieren KI-Kontexterfassung
        mgr.RecordHistory("https://secret.example.com", isPrivate: true);
        Assert.Empty(mgr.HistoryUrls);
        Assert.False(BrowserSessionManager.CanCaptureForAi(isPrivateTab: true));
        Assert.True(BrowserSessionManager.CanCaptureForAi(isPrivateTab: false));

        // Geschlossener regulärer Tab lässt sich wiederherstellen
        mgr.RecordClosedTab("Research", "Docs", "https://learn.microsoft.com", isPrivate: false);
        Assert.True(mgr.CanReopenClosedTab);
        var reopened = mgr.PopClosedTab();
        Assert.Equal("https://learn.microsoft.com", reopened?.Url);

        // Offline-Startseite lädt ohne externe Tracker oder Skripte
        string html = BrowserSessionManager.BuildOfflineStartPageHtml([new BrowserBookmark("1", "MS", "https://learn.microsoft.com", DateTimeOffset.UtcNow)]);
        Assert.Contains("NOX", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PermissionBrokerStrictlyBlocksLevel5EvenIfUserConfirmed()
    {
        var sink = new InMemoryAuditSink();
        var broker = new PermissionBroker(sink);

        var l5 = new PermissionRequest("disable_defender", "Sicherheitsdienst deaktivieren", PermissionLevel.Level5Restricted, "ai-agent");
        PermissionDecision decision = broker.Evaluate(l5, PermissionLevel.Level4CriticalAdmin, userConfirmed: true);
        Assert.False(decision.IsAllowed);
        Assert.False(decision.RequiresUserConfirmation);

        // Session-Grant & Widerruf für Level 2
        var l2 = new PermissionRequest("edit_note", "Notiz bearbeiten", PermissionLevel.Level2AuthorizedFileOrApp, "ai-agent");
        Assert.False(broker.Evaluate(l2, PermissionLevel.Level1SafeLocal, userConfirmed: false).IsAllowed);
        broker.GrantForSession("edit_note", PermissionLevel.Level2AuthorizedFileOrApp);
        Assert.True(broker.Evaluate(l2, PermissionLevel.Level1SafeLocal, userConfirmed: false).IsAllowed);
        Assert.True(broker.RevokeSessionGrant("edit_note"));
        Assert.False(broker.Evaluate(l2, PermissionLevel.Level1SafeLocal, userConfirmed: false).IsAllowed);
    }

    [Fact]
    public void ModelEngineRoutesSafelyAndRespectsHardwareAndLocalFirst()
    {
        NoxSettingsModel s = NoxSettingsStore.CreateDefaultSettings();
        Assert.Equal(6, NoxModelEngine.Profiles.Count);
        Assert.Equal(NoxModelProfile.NoxResearch, NoxModelEngine.ClassifyTask("Bitte recherchiere Quellen zum Vergleich"));
        Assert.Equal(NoxModelProfile.NoxAdvanced, NoxModelEngine.ClassifyTask("Hilf mir beim C# Debuggen dieser Architektur"));
        Assert.Equal(NoxModelProfile.NoxLocal, NoxModelEngine.ClassifyTask("Alles", containsSensitiveLocalData: true));

        // Sensible Daten mit nur Cloud-Kandidat -> KEIN Cloud-Versand!
        var cloudOnly = new AiProviderConfig("openai", "OpenAI", AiProviderKind.OpenAi, "https://api.openai.com/v1", "gpt-4o-mini", IsLocal: false, RequiresApiKey: true, "openai-key");
        NoxRoutingDecision safe = NoxModelEngine.SelectProvider("Geheimdaten", s, [cloudOnly], containsSensitiveLocalData: true);
        Assert.True(safe.IsOfflineFallback);
        Assert.Null(safe.SelectedProvider);

        Assert.Contains("3B", NoxModelEngine.RecommendLocalModelForHardware(7.8), StringComparison.Ordinal);
    }

    [Fact]
    public void ContextEngineRedactsSecretsAndEnforcesTokenBudget()
    {
        string fakeKey = "sk-" + "test0123456789" + "abcdefghijklm";
        var ctx = new NoxContextEngine { MaxTokenBudget = 60 };
        ctx.AddOrReplaceSource(new NoxContextSource("s1", "Config", $"api_key={fakeKey}", IsUntrusted: false));
        ctx.AddOrReplaceSource(new NoxContextSource("s2", "Huge", new string('A', 2000), IsUntrusted: true));

        string prompt = ctx.BuildPromptContext(out int used, out int dropped);
        Assert.DoesNotContain(fakeKey, prompt, StringComparison.Ordinal);
        Assert.True(used <= 60);
        Assert.Equal(1, dropped);
        Assert.True(ctx.RemoveSource("s1"));
    }

    [Fact]
    public void ResearchEngineIsHonestWhenNoLiveSearchConfigured()
    {
        ResearchReport report = NoxResearchEngine.BuildHonestOfflineReport("Windows 11 ConPTY");
        Assert.False(report.LiveSearchAvailable);
        Assert.Contains(report.Entries, e => e.Confidence == ResearchConfidence.Unavailable);
    }

    [Fact]
    public void UsageTrackerEnforcesGlobalDailyTokenLimit()
    {
        var tracker = new UsageTracker();
        var cloud = new AiProviderConfig("openai", "OpenAI", AiProviderKind.OpenAi, "https://api.openai.com/v1", "gpt-4o-mini", false, true, "key");
        var local = new AiProviderConfig("ollama", "Ollama", AiProviderKind.Ollama, "http://127.0.0.1:11434", "qwen2.5:3b", true, false, "");

        tracker.Record(new UsageRecord("openai", "gpt-4o-mini", 4000, 1500, 0.01m, DateTimeOffset.UtcNow));
        Assert.Equal(1, tracker.TotalRequestsToday());
        Assert.Equal(5500, tracker.TotalTokensToday());
        Assert.False(tracker.IsWithinDailyLimit(cloud, globalDailyTokenLimit: 5000));
        // Lokale Modelle bleiben auch bei erreichtem Cloud-Tokenlimit nutzbar!
        Assert.True(tracker.IsWithinDailyLimit(local, globalDailyTokenLimit: 5000));
    }
}
