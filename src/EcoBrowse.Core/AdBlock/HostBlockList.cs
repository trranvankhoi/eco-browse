namespace EcoBrowse.Core.AdBlock;

/// <summary>
/// Hosts-style blocklist with suffix matching ("a.b.example.com" also matches "b.example.com").
/// Pure, allocation-light and safe to query for every network request.
/// </summary>
public sealed class HostBlockList
{
    private readonly HashSet<string> _hosts;

    private HostBlockList(HashSet<string> hosts) => _hosts = hosts;

    public static HostBlockList Empty { get; } = new(new HashSet<string>(StringComparer.Ordinal));

    public int Count => _hosts.Count;

    public static HostBlockList FromLines(IEnumerable<string> lines)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#' || line[0] == '!') continue;

            // Accept both "host" and "0.0.0.0 host" / "127.0.0.1 host".
            var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var host = parts.Length == 1 ? parts[0] : parts[^1];

            host = Normalize(host);
            if (host.Length == 0) continue;
            if (host == "localhost" || host == "localhost.localdomain" || host == "broadcasthost") continue;
            if (host.IndexOf('.') < 0) continue;

            set.Add(host);
        }

        return new HostBlockList(set);
    }

    public static HostBlockList LoadFile(string? path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                return FromLines(File.ReadLines(path));
        }
        catch
        {
            // Fall back to an empty list: blocking is a bonus, never a startup blocker.
        }

        return Empty;
    }

    /// <summary>True when the host, or any parent domain of it, is listed.</summary>
    public bool Contains(string? host)
    {
        if (string.IsNullOrEmpty(host) || _hosts.Count == 0) return false;

        host = Normalize(host);
        if (host.Length == 0) return false;

        if (_hosts.Contains(host)) return true;

        // Walk "a.b.c.example.com" -> "b.c.example.com" -> "c.example.com" -> "example.com".
        var start = host.IndexOf('.');
        while (start >= 0 && start < host.Length - 1)
        {
            var suffix = host[(start + 1)..];
            if (suffix.IndexOf('.') < 0) break; // never match a bare TLD
            if (_hosts.Contains(suffix)) return true;
            start = host.IndexOf('.', start + 1);
        }

        return false;
    }

    private static string Normalize(string host)
    {
        host = host.Trim().TrimEnd('.').ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];

        // Strip a port if someone passed host:port.
        var colon = host.IndexOf(':');
        if (colon > 0) host = host[..colon];

        return host;
    }
}
