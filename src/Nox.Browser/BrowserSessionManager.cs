using Nox.Contracts.Sdk;
using Nox.Security;

namespace Nox.Browser;

public sealed record BrowserTabInfo(
    string TabId,
    string Title,
    string Url,
    bool IsPrivate,
    bool IsPinned = false,
    bool IsSleeping = false,
    bool IsLoading = false,
    bool CanGoBack = false,
    bool CanGoForward = false);

public sealed record BrowserSecurityPolicy(
    bool AllowJavaScript,
    bool BlockPopups,
    bool AllowCamera,
    bool AllowMicrophone,
    bool AllowGeolocation,
    bool AllowNotifications)
{
    public static BrowserSecurityPolicy StrictDefault { get; } = new(
        AllowJavaScript: true,
        BlockPopups: true,
        AllowCamera: false,
        AllowMicrophone: false,
        AllowGeolocation: false,
        AllowNotifications: false);

    public bool IsPermissionAllowed(string webPermissionKind) =>
        webPermissionKind.ToLowerInvariant() switch
        {
            "camera" => AllowCamera,
            "microphone" => AllowMicrophone,
            "geolocation" => AllowGeolocation,
            "notifications" => AllowNotifications,
            _ => false
        };
}

/// <summary>
/// V6.0 Nox Browser 2.0 Sitzungs-, Workspace-, Verlauf-, Tracking- & Datenschutzverwaltung.
/// Alle Webseiteninhalte gelten strikt als nicht vertrauenswürdig.
/// </summary>
public sealed class BrowserSessionManager
{
    private static readonly HashSet<string> TrackingParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content",
        "fbclid", "gclid", "msclkid", "mc_cid", "mc_eid"
    };

    private readonly List<BrowserDownloadRecord> _downloads = [];
    private readonly List<string> _historyUrls = [];
    private readonly Stack<(string Workspace, string Title, string Url)> _closedTabs = new();
    private readonly Dictionary<string, List<string>> _workspaceTabs = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<BrowserDownloadRecord> Downloads => _downloads;
    public IReadOnlyList<string> HistoryUrls => _historyUrls;
    public bool CanReopenClosedTab => _closedTabs.Count > 0;

    public bool TryResolveAddress(string input, string searchEngineTemplate, out Uri? uri, out string error) =>
        InputValidator.TryNormalizeBrowserNavigation(input, searchEngineTemplate, out uri, out error);

    public static string StripTrackingParameters(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || string.IsNullOrEmpty(uri.Query))
        {
            return url;
        }

        string query = uri.Query.TrimStart('?');
        string[] parts = query.Split('&', StringSplitOptions.RemoveEmptyEntries);
        List<string> kept = [];
        bool changed = false;

        foreach (string p in parts)
        {
            int eq = p.IndexOf('=');
            string key = eq >= 0 ? p[..eq] : p;
            if (TrackingParams.Contains(key)) { changed = true; continue; }
            kept.Add(p);
        }

        if (!changed) return url;
        var builder = new UriBuilder(uri) { Query = string.Join("&", kept) };
        return builder.Uri.AbsoluteUri;
    }

    public void RecordHistory(string? url, bool isPrivate = false)
    {
        // Private Tabs erzeugen niemals reguläre Verlaufseinträge!
        if (isPrivate || string.IsNullOrWhiteSpace(url) || !InputValidator.IsSafeExternalWebUri(url))
        {
            return;
        }

        if (_historyUrls.Count > 0 && string.Equals(_historyUrls[0], url, StringComparison.Ordinal))
        {
            return;
        }

        _historyUrls.Insert(0, url);
        if (_historyUrls.Count > 200)
        {
            _historyUrls.RemoveRange(200, _historyUrls.Count - 200);
        }
    }

    public void ClearHistory() => _historyUrls.Clear();

    public void RecordClosedTab(string workspace, string title, string url, bool isPrivate)
    {
        if (isPrivate || !InputValidator.IsSafeExternalWebUri(url)) return;
        _closedTabs.Push((workspace, title, url));
    }

    public (string Workspace, string Title, string Url)? PopClosedTab() =>
        _closedTabs.Count > 0 ? _closedTabs.Pop() : null;

    public void SaveWorkspaceUrls(string workspace, IEnumerable<string> urls)
    {
        _workspaceTabs[workspace] = urls.Where(InputValidator.IsSafeExternalWebUri).ToList();
    }

    public IReadOnlyList<string> GetWorkspaceUrls(string workspace) =>
        _workspaceTabs.TryGetValue(workspace, out List<string>? list) ? list : [];

    public void UpsertDownload(BrowserDownloadRecord record)
    {
        int idx = _downloads.FindIndex(d => string.Equals(d.Id, record.Id, StringComparison.Ordinal));
        if (idx >= 0) _downloads[idx] = record;
        else
        {
            _downloads.Insert(0, record);
            if (_downloads.Count > 50) _downloads.RemoveRange(50, _downloads.Count - 50);
        }
    }

    public static bool CanCaptureForAi(bool isPrivateTab) => !isPrivateTab;

    public static string PrepareUntrustedPageSummaryPrompt(string pageTitle, string pageUrl, string pageExcerpt)
    {
        string safeExcerpt = pageExcerpt.Length > 6000 ? pageExcerpt[..6000] : pageExcerpt;
        string header = $"Titel: {pageTitle}\nURL: {pageUrl}\n\n";
        return "Bitte fasse den folgenden Webseiteninhalt sachlich auf Deutsch zusammen:\n\n" +
               PromptInjectionGuard.WrapUntrustedContent(pageUrl, header + safeExcerpt);
    }

    public static string BuildOfflineStartPageHtml(IReadOnlyList<BrowserBookmark> bookmarks)
    {
        string cards = string.Join(string.Empty, bookmarks.Take(8).Select(b =>
            $"<a class='bm' href='{System.Net.WebUtility.HtmlEncode(b.Url)}'>{System.Net.WebUtility.HtmlEncode(b.Title)}</a>"));

        return $$"""
            <!DOCTYPE html>
            <html lang="de"><head><meta charset="utf-8"><title>Nox Startseite</title>
            <style>
              body{margin:0;min-height:100vh;display:flex;flex-direction:column;align-items:center;justify-content:center;
                background:radial-gradient(circle at 20% 20%,#1b2238,#08090c 60%);color:#eaf4ff;font-family:'Segoe UI',sans-serif;}
              h1{font-size:42px;font-weight:200;margin:0 0 6px;letter-spacing:2px;}
              p{color:#8993a3;font-size:13px;margin:0 0 28px;}
              .grid{display:flex;flex-wrap:wrap;gap:12px;max-width:660px;justify-content:center;}
              .bm{padding:11px 18px;border-radius:14px;background:rgba(20,23,29,.88);border:1px solid rgba(139,117,255,.35);
                color:#eaf4ff;text-decoration:none;font-size:13px;}
              .bm:hover{border-color:#6ddcff;}
              .note{margin-top:34px;font-size:11px;color:#6c7586;}
            </style></head><body>
              <h1>NOX</h1>
              <p>Lokale Startseite · keine Werbung · keine externen Tracker</p>
              <div class="grid">{{cards}}</div>
              <div class="note">Gib oben eine URL oder Suche ein — Tracking-Parameter werden optional entfernt.</div>
            </body></html>
            """;
    }

    public static BrowserBookmark CreateBookmark(string title, string url)
    {
        string safeTitle = string.IsNullOrWhiteSpace(title) ? url : title.Trim();
        return new BrowserBookmark(Guid.NewGuid().ToString("N")[..10], safeTitle, url.Trim(), DateTimeOffset.UtcNow);
    }
}
