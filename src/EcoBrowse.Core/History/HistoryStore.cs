using System.Text.Json;

namespace EcoBrowse.Core.History;

/// <summary>
/// JSON-based global history store. Records every navigation (web pages only,
/// not eco:// internal pages) with visit count and timestamps.
/// </summary>
public sealed class HistoryStore
{
    private sealed class StoreData
    {
        public List<HistoryEntry> Entries { get; set; } = new();
    }

    private readonly string _filePath;
    private readonly List<HistoryEntry> _entries = new();
    private readonly object _gate = new();

    public HistoryStore(string filePath)
    {
        _filePath = filePath;
        Load();
    }

    public int Count
    {
        get { lock (_gate) return _entries.Count; }
    }

    public IReadOnlyList<HistoryEntry> Entries
    {
        get { lock (_gate) return _entries.ToList(); }
    }

    /// <summary>Record a visit. If the URL already exists, increment count and update time.</summary>
    public void RecordVisit(string url, string title)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        if (url.StartsWith("eco://", StringComparison.OrdinalIgnoreCase)) return;

        lock (_gate)
        {
            var existing = _entries.FirstOrDefault(x => x.Url.Equals(url, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                existing.VisitCount++;
                existing.LastVisitTime = DateTime.UtcNow;
                if (!string.IsNullOrWhiteSpace(title)) existing.Title = title;
            }
            else
            {
                _entries.Add(new HistoryEntry
                {
                    Url = url,
                    Title = string.IsNullOrWhiteSpace(title) ? url : title,
                    VisitCount = 1,
                    LastVisitTime = DateTime.UtcNow,
                    FirstVisitTime = DateTime.UtcNow
                });

                // Cap history size to keep file small
                if (_entries.Count > 5000)
                {
                    _entries.RemoveRange(0, _entries.Count - 5000);
                }
            }
        }
        Save();
    }

    /// <summary>Remove entries matching a URL.</summary>
    public bool RemoveByUrl(string url)
    {
        lock (_gate)
        {
            var removed = _entries.RemoveAll(x => x.Url.Equals(url, StringComparison.OrdinalIgnoreCase)) > 0;
            if (removed) Save();
            return removed;
        }
    }

    /// <summary>Clear all history.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            Save();
        }
    }

    /// <summary>Search history by title or URL.</summary>
    public List<HistoryEntry> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return _entries.OrderByDescending(x => x.LastVisitTime).ToList();
        var q = query.Trim().ToLowerInvariant();
        lock (_gate)
        {
            return _entries
                .Where(x => x.Title.ToLowerInvariant().Contains(q) || x.Url.ToLowerInvariant().Contains(q))
                .OrderByDescending(x => x.LastVisitTime)
                .ToList();
        }
    }

    public void Save()
    {
        lock (_gate)
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var data = new StoreData { Entries = _entries };
            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            var tmp = _filePath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _filePath, true);
        }
    }

    private void Load()
    {
        lock (_gate)
        {
            _entries.Clear();
            if (!File.Exists(_filePath)) return;
            try
            {
                var json = File.ReadAllText(_filePath);
                var data = JsonSerializer.Deserialize<StoreData>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (data is not null) _entries.AddRange(data.Entries);
            }
            catch
            {
                // Corrupt file - start fresh
            }
        }
    }
}
