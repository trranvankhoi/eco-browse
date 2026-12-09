using System.Text.Json;
using EcoBrowse.Core.Passwords;

namespace EcoBrowse.Core.Passwords;

/// <summary>
/// Simple JSON-based password store.
/// TODO: Replace with DPAPI-encrypted storage on Windows.
/// </summary>
public sealed class PasswordStore
{
    private readonly string _filePath;
    private readonly List<PasswordEntry> _entries = new();
    private readonly object _gate = new();

    public PasswordStore(string filePath)
    {
        _filePath = filePath;
        Load();
    }

    public IReadOnlyList<PasswordEntry> Entries
    {
        get
        {
            lock (_gate) return _entries.ToList();
        }
    }

    public int Count
    {
        get { lock (_gate) return _entries.Count; }
    }

    /// <summary>
    /// Adds or updates an entry (upsert by Key).
    /// </summary>
    public void Upsert(PasswordEntry entry)
    {
        if (entry is null) throw new ArgumentNullException(nameof(entry));
        
        lock (_gate)
        {
            var existingIndex = _entries.FindIndex(e => e.Key.Equals(entry.Key, StringComparison.OrdinalIgnoreCase));
            entry.UpdatedUtc = DateTime.UtcNow;
            
            if (existingIndex >= 0)
            {
                // Preserve original creation time
                entry.CreatedUtc = _entries[existingIndex].CreatedUtc;
                _entries[existingIndex] = entry;
            }
            else
            {
                _entries.Add(entry);
            }
        }
    }

    /// <summary>
    /// Adds multiple entries (bulk upsert).
    /// </summary>
    public int UpsertRange(IEnumerable<PasswordEntry> entries)
    {
        int count = 0;
        foreach (var e in entries)
        {
            Upsert(e);
            count++;
        }
        return count;
    }

    /// <summary>
    /// Removes an entry by key.
    /// </summary>
    public bool Remove(string key)
    {
        lock (_gate)
        {
            return _entries.RemoveAll(e => e.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) > 0;
        }
    }

    /// <summary>
    /// Finds an entry by key.
    /// </summary>
    public PasswordEntry? Find(string key)
    {
        lock (_gate)
        {
            return _entries.FirstOrDefault(e => e.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Searches entries by URL, username, or name (case-insensitive).
    /// </summary>
    public List<PasswordEntry> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Entries.ToList();
        
        var q = query.Trim().ToLowerInvariant();
        lock (_gate)
        {
            return _entries
                .Where(e => e.Url.ToLowerInvariant().Contains(q) 
                         || e.Username.ToLowerInvariant().Contains(q)
                         || e.Name.ToLowerInvariant().Contains(q))
                .OrderBy(e => e.Url)
                .ToList();
        }
    }

    /// <summary>
    /// Saves to disk.
    /// </summary>
    public void Save()
    {
        lock (_gate)
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var json = JsonSerializer.Serialize(_entries, new JsonSerializerOptions
            {
                WriteIndented = true
            });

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
                var loaded = JsonSerializer.Deserialize<List<PasswordEntry>>(json);
                if (loaded != null) _entries.AddRange(loaded);
            }
            catch (Exception ex)
            {
                // Corrupt file - start fresh, log if needed
                System.Diagnostics.Debug.WriteLine($"PasswordStore load error: {ex.Message}");
            }
        }
    }
}
