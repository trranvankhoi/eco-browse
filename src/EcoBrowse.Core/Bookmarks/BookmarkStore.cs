using System.Text.Json;

namespace EcoBrowse.Core.Bookmarks;

/// <summary>
/// JSON-based bookmark store. Bookmarks and folders are kept in separate lists
/// inside a single wrapper object for clean serialization.
/// </summary>
public sealed class BookmarkStore
{
    private sealed class StoreData
    {
        public List<Bookmark> Bookmarks { get; set; } = new();
        public List<BookmarkFolder> Folders { get; set; } = new();
    }

    private readonly string _filePath;
    private readonly List<Bookmark> _bookmarks = new();
    private readonly List<BookmarkFolder> _folders = new();
    private readonly object _gate = new();

    public BookmarkStore(string filePath)
    {
        _filePath = filePath;
        Load();
    }

    public int Count => _bookmarks.Count + _folders.Count;

    public IReadOnlyList<Bookmark> Bookmarks
    {
        get { lock (_gate) return _bookmarks.ToList(); }
    }

    public IReadOnlyList<BookmarkFolder> Folders
    {
        get { lock (_gate) return _folders.ToList(); }
    }

    public void AddBookmark(Bookmark bookmark)
    {
        if (bookmark is null) throw new ArgumentNullException(nameof(bookmark));
        lock (_gate)
        {
            bookmark.DateModified = DateTime.UtcNow;
            _bookmarks.Add(bookmark);
        }
        Save();
    }

    public void AddFolder(BookmarkFolder folder)
    {
        if (folder is null) throw new ArgumentNullException(nameof(folder));
        lock (_gate)
        {
            _folders.Add(folder);
        }
        Save();
    }

    public bool RemoveBookmark(string id)
    {
        lock (_gate)
        {
            var removed = _bookmarks.RemoveAll(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) > 0;
            if (removed) Save();
            return removed;
        }
    }

    public bool RemoveFolder(string id)
    {
        lock (_gate)
        {
            var removed = _folders.RemoveAll(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) > 0;
            // Also remove bookmarks inside this folder (move them to top-level)
            var moved = _bookmarks.Where(x => x.FolderId?.Equals(id, StringComparison.OrdinalIgnoreCase) == true).ToList();
            foreach (var b in moved) b.FolderId = null;
            if (removed || moved.Count > 0) Save();
            return removed;
        }
    }

    public bool UpdateBookmark(string id, Action<Bookmark> mutate)
    {
        lock (_gate)
        {
            var b = _bookmarks.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (b is null) return false;
            mutate(b);
            b.DateModified = DateTime.UtcNow;
            Save();
            return true;
        }
    }

    public Bookmark? FindBookmark(string id)
    {
        lock (_gate) return _bookmarks.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Find a bookmark by exact URL.</summary>
    public Bookmark? FindBookmarkByUrl(string url)
    {
        lock (_gate) return _bookmarks.FirstOrDefault(x => x.Url.Equals(url, StringComparison.OrdinalIgnoreCase));
    }

    public BookmarkFolder? FindFolder(string id)
    {
        lock (_gate) return _folders.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }

    public List<Bookmark> GetTopLevelBookmarks()
    {
        lock (_gate)
        {
            return _bookmarks
                .Where(x => string.IsNullOrEmpty(x.FolderId))
                .OrderBy(x => x.Position)
                .ThenBy(x => x.DateAdded)
                .ToList();
        }
    }

    public List<Bookmark> GetBookmarksInFolder(string? folderId)
    {
        lock (_gate)
        {
            return _bookmarks
                .Where(x => string.Equals(x.FolderId, folderId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.Position)
                .ThenBy(x => x.DateAdded)
                .ToList();
        }
    }

    public List<BookmarkFolder> GetTopLevelFolders()
    {
        lock (_gate)
        {
            return _folders
                .Where(x => string.IsNullOrEmpty(x.ParentFolderId))
                .OrderBy(x => x.Position)
                .ThenBy(x => x.DateAdded)
                .ToList();
        }
    }

    public List<BookmarkFolder> GetFoldersInFolder(string? parentFolderId)
    {
        lock (_gate)
        {
            return _folders
                .Where(x => string.Equals(x.ParentFolderId, parentFolderId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.Position)
                .ThenBy(x => x.DateAdded)
                .ToList();
        }
    }

    public List<Bookmark> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return GetTopLevelBookmarks();
        var q = query.Trim().ToLowerInvariant();
        lock (_gate)
        {
            return _bookmarks
                .Where(x => x.Title.ToLowerInvariant().Contains(q) || x.Url.ToLowerInvariant().Contains(q))
                .OrderBy(x => x.Title)
                .ToList();
        }
    }

    public bool MoveBookmark(string id, int newPosition, string? newFolderId = null)
    {
        lock (_gate)
        {
            var b = _bookmarks.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (b is null) return false;
            b.Position = newPosition;
            b.FolderId = newFolderId;
            b.DateModified = DateTime.UtcNow;
            Save();
            return true;
        }
    }

    public void Save()
    {
        lock (_gate)
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var data = new StoreData { Bookmarks = _bookmarks, Folders = _folders };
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
            _bookmarks.Clear();
            _folders.Clear();
            if (!File.Exists(_filePath)) return;
            try
            {
                var json = File.ReadAllText(_filePath);
                var data = JsonSerializer.Deserialize<StoreData>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (data is not null)
                {
                    _bookmarks.AddRange(data.Bookmarks);
                    _folders.AddRange(data.Folders);
                }
            }
            catch
            {
                // Corrupt file - start fresh
            }
        }
    }
}
