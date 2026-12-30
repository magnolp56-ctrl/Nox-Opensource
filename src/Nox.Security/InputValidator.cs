namespace Nox.Security;

/// <summary>
/// Validiert Endpunkte, URLs und Benutzereingaben vor Netzwerk- oder Prozessaufrufen.
/// </summary>
public static class InputValidator
{
    public static bool TryValidateProviderEndpoint(string rawUrl, bool allowLocalHttp, out Uri? normalizedUri, out string error)
    {
        normalizedUri = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            error = "Endpunkt-URL darf nicht leer sein.";
            return false;
        }

        if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out Uri? uri))
        {
            error = "Ungültige Endpunkt-URL.";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            error = "Benutzerinformationen innerhalb einer URL sind nicht erlaubt.";
            return false;
        }

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            normalizedUri = uri;
            return true;
        }

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            allowLocalHttp &&
            IsLoopbackOrLocalHost(uri))
        {
            normalizedUri = uri;
            return true;
        }

        error = allowLocalHttp
            ? "Externe Endpunkte müssen HTTPS verwenden. Unverschlüsseltes HTTP ist nur für localhost/127.0.0.1 zulässig."
            : "Dieser Endpunkt muss HTTPS verwenden.";
        return false;
    }

    public static bool IsLoopbackOrLocalHost(Uri uri)
    {
        if (uri.IsLoopback)
        {
            return true;
        }

        string host = uri.Host.ToLowerInvariant();
        return host is "localhost" or "127.0.0.1" or "::1";
    }

    public static bool IsAllowedMsSettingsUri(string rawUri)
    {
        if (string.IsNullOrWhiteSpace(rawUri))
        {
            return false;
        }

        string trimmed = rawUri.Trim();
        return trimmed.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase) &&
               !trimmed.Contains(' ', StringComparison.Ordinal) &&
               !trimmed.Contains('"', StringComparison.Ordinal) &&
               !trimmed.Contains('&', StringComparison.Ordinal) &&
               !trimmed.Contains(';', StringComparison.Ordinal) &&
               !trimmed.Contains('|', StringComparison.Ordinal) &&
               !trimmed.Contains('\r', StringComparison.Ordinal) &&
               !trimmed.Contains('\n', StringComparison.Ordinal);
    }

    /// <summary>
    /// Validiert eine Browser-Navigation strikt: erlaubt nur http/https und wandelt Suchbegriffe sicher um.
    /// Blockiert gefährliche Schemata wie javascript:, file:, data:, vbscript:.
    /// </summary>
    public static bool TryNormalizeBrowserNavigation(
        string? rawInput,
        string searchTemplate,
        out Uri? normalizedUri,
        out string error)
    {
        normalizedUri = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(rawInput))
        {
            error = "Adresse oder Suchbegriff darf nicht leer sein.";
            return false;
        }

        string trimmed = rawInput.Trim();

        // Gefährliche oder lokale Schemata explizit blockieren
        string lower = trimmed.ToLowerInvariant();
        if (lower.StartsWith("javascript:", StringComparison.Ordinal) ||
            lower.StartsWith("vbscript:", StringComparison.Ordinal) ||
            lower.StartsWith("file:", StringComparison.Ordinal) ||
            lower.StartsWith("data:", StringComparison.Ordinal) ||
            lower.StartsWith("ms-", StringComparison.Ordinal))
        {
            error = "Dieses URL-Schema wird aus Sicherheitsgründen blockiert.";
            return false;
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? direct) &&
            (direct.Scheme == Uri.UriSchemeHttp || direct.Scheme == Uri.UriSchemeHttps))
        {
            if (!string.IsNullOrEmpty(direct.UserInfo))
            {
                error = "Benutzerinformationen innerhalb einer URL sind nicht erlaubt.";
                return false;
            }

            normalizedUri = direct;
            return true;
        }

        // Domain ohne Schema erkennen (z. B. "example.com" oder "learn.microsoft.com/de-de")
        bool looksLikeHost = !trimmed.Contains(' ', StringComparison.Ordinal) &&
                             trimmed.Contains('.', StringComparison.Ordinal) &&
                             !trimmed.StartsWith('.');
        if (looksLikeHost && Uri.TryCreate("https://" + trimmed, UriKind.Absolute, out Uri? hostUri))
        {
            if (!string.IsNullOrEmpty(hostUri.UserInfo))
            {
                error = "Benutzerinformationen innerhalb einer URL sind nicht erlaubt.";
                return false;
            }

            normalizedUri = hostUri;
            return true;
        }

        // Suchbegriff über konfigurierte Suchmaschine
        string template = string.IsNullOrWhiteSpace(searchTemplate) || !searchTemplate.Contains("{query}", StringComparison.Ordinal)
            ? "https://www.startpage.com/sp/search?query={query}"
            : searchTemplate;
        string encoded = Uri.EscapeDataString(trimmed);
        string searchUrl = template.Replace("{query}", encoded, StringComparison.Ordinal);

        if (Uri.TryCreate(searchUrl, UriKind.Absolute, out Uri? finalSearch) &&
            finalSearch.Scheme == Uri.UriSchemeHttps)
        {
            normalizedUri = finalSearch;
            return true;
        }

        error = "Ungültige Zieladresse oder Suchvorlage.";
        return false;
    }

    public static bool IsSafeExternalWebUri(string? rawUri)
    {
        if (string.IsNullOrWhiteSpace(rawUri)) return false;
        return Uri.TryCreate(rawUri.Trim(), UriKind.Absolute, out Uri? uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
               string.IsNullOrEmpty(uri.UserInfo);
    }
}
