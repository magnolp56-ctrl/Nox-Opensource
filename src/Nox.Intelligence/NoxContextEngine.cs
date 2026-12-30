using Nox.Security;

namespace Nox.Intelligence;

public sealed record NoxContextSource(string Id, string Label, string Content, bool IsUntrusted = false);

/// <summary>
/// V6.0 Nox Context Engine — explizite, entfernbare Kontextquellen mit Token-Budget
/// und Secret-Redaktion. Beobachtet niemals unbemerkt den gesamten Bildschirm/PC.
/// </summary>
public sealed class NoxContextEngine
{
    private readonly List<NoxContextSource> _sources = [];
    public int MaxTokenBudget { get; set; } = 3000;

    public IReadOnlyList<NoxContextSource> Sources => _sources;

    public void AddOrReplaceSource(NoxContextSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _sources.RemoveAll(s => string.Equals(s.Id, source.Id, StringComparison.OrdinalIgnoreCase));
        _sources.Add(source with { Content = SecretRedactor.Redact(source.Content) });
    }

    public bool RemoveSource(string id) =>
        _sources.RemoveAll(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;

    public void Clear() => _sources.Clear();

    public static int EstimateTokens(string text) =>
        string.IsNullOrEmpty(text) ? 0 : Math.Max(1, (int)Math.Ceiling(text.Length / 4.0));

    public int GetEstimatedTotalTokens() => _sources.Sum(s => EstimateTokens(s.Content));

    public string BuildPromptContext(out int usedTokens, out int droppedSources)
    {
        usedTokens = 0;
        droppedSources = 0;
        var chunks = new List<string>();

        foreach (NoxContextSource s in _sources)
        {
            string body = s.IsUntrusted ? PromptInjectionGuard.WrapUntrustedContent(s.Label, s.Content) : s.Content;
            int cost = EstimateTokens(body);
            if (usedTokens + cost > MaxTokenBudget)
            {
                droppedSources++;
                continue;
            }
            usedTokens += cost;
            chunks.Add($"[Kontext: {s.Label}]\n{body}");
        }

        return string.Join("\n\n", chunks);
    }
}
