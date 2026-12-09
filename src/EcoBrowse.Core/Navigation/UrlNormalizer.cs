namespace EcoBrowse.Core.Navigation;

/// <summary>
/// Turns whatever the user typed into something safe to navigate to.
/// Anything that is not clearly http(s)/file/about/chrome-extension becomes a search,
/// which also neutralises javascript:/data:/custom-protocol tricks from the address bar.
/// </summary>
public static class UrlNormalizer
{
    private static readonly string[] AllowedSchemes =
    {
        "http", "https", "file", "about", "chrome-extension", "edge", "view-source"
    };

    public static string Normalize(string? input, string searchUrl, string homePage, bool httpsOnly = false,
        IEnumerable<SearchEngine>? searchEngines = null)
    {
        input = (input ?? "").Trim();
        if (input.Length == 0) return homePage;

        // Built-in pages are resolved before the scheme allowlist so the
        // address bar can return to them without treating "eco:" as a web protocol.
        if (InternalPages.IsInternal(input))
        {
            if (InternalPages.IsNewTab(input)) return InternalPages.NewTab;
            return input;
        }

        // Existing local files/folders can be opened directly from the address bar.
        try
        {
            if (Path.IsPathRooted(input) && (File.Exists(input) || Directory.Exists(input)))
                return new Uri(Path.GetFullPath(input)).AbsoluteUri;
        }
        catch
        {
            // Not a usable path; continue as URL/search.
        }

        if (input.StartsWith("//", StringComparison.Ordinal))
            input = "https:" + input;

        // A leading "scheme:" is only trusted when the scheme is allowlisted.
        // Anything else (javascript:, data:, ms-settings:, ...) becomes a search,
        // which also neutralises protocol tricks typed into the address bar.
        var schemeEnd = input.IndexOf(':');
        if (schemeEnd > 0 && !input.AsSpan(0, schemeEnd).ContainsAny('/', '?', '#'))
        {
            var scheme = input[..schemeEnd];

            if (scheme.Equals("about", StringComparison.OrdinalIgnoreCase))
                return input; // about:blank and friends are not valid absolute URIs

            if (AllowedSchemes.Contains(scheme, StringComparer.OrdinalIgnoreCase) &&
                Uri.TryCreate(input, UriKind.Absolute, out var abs))
            {
                // HTTPS-only upgrades public HTTP URLs; loopback/LAN addresses stay HTTP
                // because dev servers and routers rarely have certificates.
                if (httpsOnly && abs.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                    !IsLocalOrPrivate(abs.Host))
                {
                    return UpgradeToHttps(abs);
                }

                return abs.AbsoluteUri;
            }

            // "javascript://..." or "chrome://..." style input: never navigate.
            if (input.Length > schemeEnd + 2 &&
                input[schemeEnd + 1] == '/' && input[schemeEnd + 2] == '/')
            {
                return Search(searchUrl, input);
            }

            // Otherwise it is a host:port (localhost:8080) — fall through to host detection.
        }

        if (LooksLikeHost(input))
            return (PrefersHttp(input) ? "http://" : "https://") + input;

        // Keyword search: "g keyword", "ddg keyword", etc.
        var keywordResult = SearchEngineResolver.ResolveKeywordSearch(input,
            searchEngines ?? Enumerable.Empty<SearchEngine>(), searchUrl);
        if (keywordResult is not null) return keywordResult;

        return Search(searchUrl, input);
    }

    public static string UpgradeToHttps(Uri uri)
    {
        try
        {
            var builder = new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps };
            if (uri.IsDefaultPort || uri.Port == 80) builder.Port = -1;
            return builder.Uri.AbsoluteUri;
        }
        catch
        {
            return uri.AbsoluteUri;
        }
    }

    /// <summary>
    /// Loopback, .local and private LAN addresses almost always run plain HTTP
    /// (dev servers, routers). Forcing HTTPS there makes typed addresses fail.
    /// </summary>
    public static bool IsLocalOrPrivate(string input)
    {
        var host = (input ?? "").Trim();

        // Accept a full URL or a bare host:port.
        if (host.Contains("://", StringComparison.Ordinal) &&
            Uri.TryCreate(host, UriKind.Absolute, out var parsed))
        {
            host = parsed.Host;
        }

        // IPv6 literal, with or without brackets and port.
        var bracket = host.IndexOf('[');
        if (bracket >= 0)
        {
            var end = host.IndexOf(']', bracket + 1);
            if (end > bracket + 1 &&
                System.Net.IPAddress.TryParse(host[(bracket + 1)..end], out var v6) &&
                v6.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                return System.Net.IPAddress.IsLoopback(v6) ||
                       v6.IsIPv6LinkLocal ||
                       v6.IsIPv6SiteLocal ||
                       v6.Equals(System.Net.IPAddress.IPv6Any) ||
                       v6.Equals(System.Net.IPAddress.IPv6None);
            }
        }

        var slash = host.IndexOf('/');
        if (slash >= 0) host = host[..slash];
        var query = host.IndexOf('?');
        if (query >= 0) host = host[..query];
        var fragment = host.IndexOf('#');
        if (fragment >= 0) host = host[..fragment];
        var colon = host.IndexOf(':');
        if (colon > 0) host = host[..colon];
        host = host.TrimEnd('.');

        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!System.Net.IPAddress.TryParse(host, out var address) ||
            address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            return false;

        var bytes = address.GetAddressBytes();
        return bytes[0] == 127
            || bytes[0] == 10
            || (bytes[0] == 192 && bytes[1] == 168)
            || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
            || (bytes[0] == 169 && bytes[1] == 254);
    }

    /// <summary>Backwards-compatible name used inside Normalize().</summary>
    private static bool PrefersHttp(string input) => IsLocalOrPrivate(input);

    /// <summary>True for "example.com", "localhost:8080", "192.168.1.1/x" but not "hello world".</summary>
    public static bool LooksLikeHost(string input)
    {
        if (input.Length == 0) return false;
        if (input.Any(char.IsWhiteSpace)) return false;
        if (input.StartsWith('.')) return false;

        // IPv6 literal: [::1], [::1]:8080, [2001:db8::1]/path
        if (input[0] == '[')
        {
            var end = input.IndexOf(']');
            if (end <= 1) return false;
            return System.Net.IPAddress.TryParse(input[1..end], out var v6) &&
                   v6.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6;
        }

        var host = input;
        var slash = host.IndexOf('/');
        if (slash >= 0) host = host[..slash];
        var query = host.IndexOf('?');
        if (query >= 0) host = host[..query];
        var colon = host.IndexOf(':');
        if (colon > 0) host = host[..colon];
        if (host.Length == 0) return false;

        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return true;

        // IPv4 literal
        if (host.All(c => char.IsDigit(c) || c == '.'))
        {
            var parts = host.Split('.');
            return parts.Length == 4 && parts.All(p => p.Length is > 0 and <= 3);
        }

        // Domain: at least one dot and a sane TLD.
        var lastDot = host.LastIndexOf('.');
        if (lastDot <= 0 || lastDot == host.Length - 1) return false;
        var tld = host[(lastDot + 1)..];
        return tld.Length >= 2 && tld.All(c => char.IsLetter(c) || char.IsDigit(c));
    }

    private static string Search(string searchUrl, string query)
    {
        var url = searchUrl.EndsWith("=", StringComparison.Ordinal) || searchUrl.EndsWith('?')
            ? searchUrl + Uri.EscapeDataString(query)
            : searchUrl + (searchUrl.Contains('?') ? "&q=" : "?q=") + Uri.EscapeDataString(query);
        return url;
    }
}
