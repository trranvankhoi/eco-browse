using System.Text.Json.Serialization;

namespace EcoBrowse.Core.Bookmarks;

/// <summary>
/// A single saved bookmark.
/// </summary>
public sealed class Bookmark
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string? FolderId { get; set; }
    public int Position { get; set; } = 0;
    public DateTime DateAdded { get; set; } = DateTime.UtcNow;
    public DateTime DateModified { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    public bool IsFolder => false;

    public override string ToString() => $"{Title} ({Url})";
}

/// <summary>
/// A folder that can contain bookmarks.
/// </summary>
public sealed class BookmarkFolder
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "";
    public string? ParentFolderId { get; set; }
    public int Position { get; set; } = 0;
    public DateTime DateAdded { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    public bool IsFolder => true;

    public override string ToString() => Name;
}
