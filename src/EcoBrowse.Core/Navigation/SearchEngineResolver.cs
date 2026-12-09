namespace EcoBrowse.Core.Navigation;

/// <summary>
/// Resolves keyword-prefixed searches (e.g. "g keyword" -> Google search).
/// </summary>
public static class SearchEngineResolver
{
    /// <summary>
    /// If input starts with a known keyword followed by a space, returns the
    /// search URL with the rest of the input as the query. Otherwise returns null.
    /// </summary>
    public static string? ResolveKeywordSearch(string input, IEnumerable<SearchEngine> engines, string defaultSearchUrl)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        var spaceIdx = input.IndexOf(' ');
        if (spaceIdx <= 0) return null;

        var keyword = input[..spaceIdx].Trim();
        var query = input[(spaceIdx + 1)..].Trim();

        if (query.Length == 0) return null;

        foreach (var engine in engines)
        {
            if (string.Equals(engine.Keyword, keyword, StringComparison.OrdinalIgnoreCase))
            {
                return string.Format(engine.UrlTemplate, Uri.EscapeDataString(query));
            }
        }

        return null;
    }

    /// <summary>Returns the default search URL for a plain query (no keyword).</summary>
    public static string DefaultSearch(string query, string defaultSearchUrl)
    {
        var url = defaultSearchUrl.EndsWith("=", StringComparison.Ordinal) || defaultSearchUrl.EndsWith('?')
            ? defaultSearchUrl + Uri.EscapeDataString(query)
            : defaultSearchUrl + (defaultSearchUrl.Contains('?') ? "&q=" : "?q=") + Uri.EscapeDataString(query);
        return url;
    }
}
