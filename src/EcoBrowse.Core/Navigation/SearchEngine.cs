using System.Text.Json.Serialization;

namespace EcoBrowse.Core.Navigation;

/// <summary>
/// A search engine with a keyword shortcut (e.g. "g" for Google, "ddg" for DuckDuckGo).
/// </summary>
public sealed class SearchEngine
{
    public string Name { get; set; } = "";
    public string Keyword { get; set; } = ""; // e.g. "g", "ddg", "b"
    public string UrlTemplate { get; set; } = ""; // e.g. "https://www.google.com/search?q={0}"
    public bool IsDefault { get; set; }

    [JsonIgnore]
    public string Display => string.IsNullOrEmpty(Keyword) ? Name : $"{Name} ({Keyword})";
}
