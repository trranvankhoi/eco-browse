namespace EcoBrowse.Core.AdBlock;

/// <summary>
/// Decides whether a network request should be cancelled before it reaches the renderer.
/// Thread-safe counters so the UI can display "blocked" without locking.
/// </summary>
public sealed class AdBlocker
{
    private long _blocked;
    private long _checked;
    private volatile bool _enabled = true;

    public AdBlocker(HostBlockList list, bool enabled)
    {
        List = list ?? HostBlockList.Empty;
        _enabled = enabled;
    }

    public HostBlockList List { get; }

    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    public long BlockedCount => Interlocked.Read(ref _blocked);
    public long CheckedCount => Interlocked.Read(ref _checked);

    public void ResetCounters()
    {
        Interlocked.Exchange(ref _blocked, 0);
        Interlocked.Exchange(ref _checked, 0);
    }

    public bool ShouldBlock(string? uri)
    {
        if (!_enabled) return false;
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed)) return false;
        if (!IsHttp(parsed.Scheme)) return false;

        Interlocked.Increment(ref _checked);
        if (!List.Contains(parsed.Host)) return false;

        Interlocked.Increment(ref _blocked);
        return true;
    }

    public static bool IsHttp(string scheme) =>
        scheme.Equals("http", StringComparison.OrdinalIgnoreCase) ||
        scheme.Equals("https", StringComparison.OrdinalIgnoreCase);
}
