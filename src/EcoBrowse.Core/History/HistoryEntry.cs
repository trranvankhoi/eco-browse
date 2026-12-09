using System.Text.Json.Serialization;

namespace EcoBrowse.Core.History;

/// <summary>
/// A single history entry: one visit to a URL.
/// </summary>
public sealed class HistoryEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public int VisitCount { get; set; } = 1;
    public DateTime LastVisitTime { get; set; } = DateTime.UtcNow;
    public DateTime FirstVisitTime { get; set; } = DateTime.UtcNow;

    public override string ToString() => $"{Title} ({Url})";
}
