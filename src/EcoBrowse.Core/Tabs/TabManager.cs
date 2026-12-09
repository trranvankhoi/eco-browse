namespace EcoBrowse.Core.Tabs;

/// <summary>
/// A tab is intentionally cheap: a URL plus a small back/forward list.
/// It does NOT own a browser process; the pool decides which tabs get a live view.
/// </summary>
public sealed class Tab
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Url { get; set; } = "";
    public string Title { get; set; } = "Tab mới";
    public List<string> History { get; } = new();
    public int HistoryIndex { get; set; } = -1;
    public bool IsSuspended { get; set; } = true;
    public bool IsPinned { get; set; }
    public double ScrollY { get; set; }

    public bool CanGoBack => HistoryIndex > 0;
    public bool CanGoForward => HistoryIndex >= 0 && HistoryIndex < History.Count - 1;

    public string? CurrentHistoryUrl =>
        HistoryIndex >= 0 && HistoryIndex < History.Count ? History[HistoryIndex] : null;

    public void RecordNavigation(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        if (string.Equals(CurrentHistoryUrl, url, StringComparison.Ordinal))
        {
            Url = url;
            return;
        }

        // Drop the forward branch, then append.
        if (HistoryIndex < History.Count - 1)
            History.RemoveRange(HistoryIndex + 1, History.Count - HistoryIndex - 1);

        // Guard against runaway history lists in very long sessions.
        if (History.Count >= 200)
        {
            var drop = History.Count - 150;
            History.RemoveRange(0, drop);
            HistoryIndex -= drop;
        }

        History.Add(url);
        HistoryIndex = History.Count - 1;
        Url = url;
    }

    public bool StepBack()
    {
        if (!CanGoBack) return false;
        HistoryIndex--;
        Url = History[HistoryIndex];
        return true;
    }

    public bool StepForward()
    {
        if (!CanGoForward) return false;
        HistoryIndex++;
        Url = History[HistoryIndex];
        return true;
    }
}

public sealed class SessionTab
{
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public List<string> History { get; set; } = new();
    public int HistoryIndex { get; set; }
    public bool IsPinned { get; set; }
}

public sealed class Session
{
    public List<SessionTab> Tabs { get; set; } = new();
    public int ActiveIndex { get; set; }
}

public sealed class TabManager
{
    private readonly List<Tab> _tabs = new();

    public IReadOnlyList<Tab> Tabs => _tabs;
    public Tab? Active { get; private set; }
    public int MaxTabs { get; set; } = 40;

    public event Action? Changed;

    public Tab Open(string url, bool activate = true, string title = "Tab mới")
    {
        var tab = new Tab { Url = url };
        tab.RecordNavigation(url);
        tab.Title = title;
        _tabs.Add(tab);

        if (activate) Active = tab;
        TrimExcessTabs(tab);
        RaiseChanged();
        return tab;
    }

    public bool Close(Tab tab)
    {
        var index = _tabs.IndexOf(tab);
        if (index < 0) return false;

        _tabs.RemoveAt(index);

        if (ReferenceEquals(Active, tab))
        {
            Active = _tabs.Count == 0 ? null : _tabs[Math.Min(index, _tabs.Count - 1)];
        }

        RaiseChanged();
        return true;
    }

    public void Activate(Tab tab)
    {
        if (!_tabs.Contains(tab)) return;
        if (ReferenceEquals(Active, tab)) return;
        Active = tab;
        RaiseChanged();
    }

    public Tab? Find(Guid id)
    {
        foreach (var tab in _tabs)
            if (tab.Id == id) return tab;
        return null;
    }

    public IEnumerable<Tab> SuspendedTabs()
    {
        foreach (var tab in _tabs)
            if (tab.IsSuspended) yield return tab;
    }

    public void MoveTo(Tab tab, int newIndex)
    {
        var oldIndex = _tabs.IndexOf(tab);
        if (oldIndex < 0) return;
        newIndex = Math.Clamp(newIndex, 0, _tabs.Count - 1);
        if (oldIndex == newIndex) return;
        _tabs.RemoveAt(oldIndex);
        _tabs.Insert(newIndex, tab);
        NormalizePinnedOrder();
        RaiseChanged();
    }

    public void SetPinned(Tab tab, bool pinned)
    {
        if (!_tabs.Contains(tab)) return;
        if (tab.IsPinned == pinned) return;
        tab.IsPinned = pinned;
        NormalizePinnedOrder();
        RaiseChanged();
    }

    public void CloseOthers(Tab keep)
    {
        for (var i = _tabs.Count - 1; i >= 0; i--)
        {
            var t = _tabs[i];
            if (ReferenceEquals(t, keep) || t.IsPinned) continue;
            _tabs.RemoveAt(i);
        }
        if (!_tabs.Contains(keep)) _tabs.Add(keep);
        if (Active is null || !_tabs.Contains(Active)) Active = keep;
        NormalizePinnedOrder();
        RaiseChanged();
    }

    public void CloseToRight(Tab from)
    {
        var index = _tabs.IndexOf(from);
        if (index < 0) return;
        for (var i = _tabs.Count - 1; i > index; i--)
        {
            if (_tabs[i].IsPinned) continue;
            _tabs.RemoveAt(i);
        }
        if (Active is not null && !_tabs.Contains(Active)) Active = from;
        RaiseChanged();
    }

    public void NormalizePinnedOrder()
    {
        var stable = _tabs.OrderByDescending(t => t.IsPinned).ToList();
        if (stable.SequenceEqual(_tabs)) return;
        _tabs.Clear();
        _tabs.AddRange(stable);
    }

    private void TrimExcessTabs(Tab keep)
    {
        while (_tabs.Count > Math.Max(1, MaxTabs))
        {
            // Prefer dropping a background tab, never the one just opened / active one.
            var victim = _tabs.FirstOrDefault(t => !ReferenceEquals(t, keep) && !ReferenceEquals(t, Active));
            if (victim is null) break;
            _tabs.Remove(victim);
        }
    }

    public Session ToSession()
    {
        var session = new Session { ActiveIndex = Math.Max(0, Active is null ? 0 : _tabs.IndexOf(Active)) };
        foreach (var tab in _tabs)
        {
            session.Tabs.Add(new SessionTab
            {
                Url = tab.Url,
                Title = tab.Title,
                History = new List<string>(tab.History),
                HistoryIndex = tab.HistoryIndex,
                IsPinned = tab.IsPinned
            });
        }
        return session;
    }

    public static TabManager FromSession(Session? session, string fallbackUrl)
    {
        var manager = new TabManager();
        if (session is not null && session.Tabs.Count > 0)
        {
            foreach (var st in session.Tabs)
            {
                var tab = new Tab
                {
                    Url = st.Url,
                    Title = string.IsNullOrEmpty(st.Title) ? st.Url : st.Title,
                    IsPinned = st.IsPinned
                };
                tab.History.AddRange(st.History.Count > 0 ? st.History : new[] { st.Url });
                tab.HistoryIndex = Math.Clamp(st.HistoryIndex, 0, tab.History.Count - 1);
                manager._tabs.Add(tab);
            }
            manager.NormalizePinnedOrder();

            manager.Active = manager._tabs[Math.Clamp(session.ActiveIndex, 0, manager._tabs.Count - 1)];
        }

        if (manager._tabs.Count == 0)
        {
            var tab = new Tab { Url = fallbackUrl };
            tab.RecordNavigation(fallbackUrl);
            manager._tabs.Add(tab);
            manager.Active = tab;
        }

        return manager;
    }

    /// <summary>Replaces the current tabs with a saved session (or a single fallback tab).</summary>
    public void LoadFrom(Session? session, string fallbackUrl)
    {
        var restored = FromSession(session, fallbackUrl);
        _tabs.Clear();
        _tabs.AddRange(restored._tabs);
        Active = restored.Active;
        RaiseChanged();
    }

    private void RaiseChanged() => Changed?.Invoke();
}
