using System.Text.Json.Serialization;

namespace EcoBrowse.Core.Passwords;

/// <summary>
/// Represents a saved login credential.
/// </summary>
public sealed class PasswordEntry
{
    /// <summary>Display name (from CSV "name" column).</summary>
    public string Name { get; set; } = "";

    /// <summary>Origin URL (from CSV "url" column).</summary>
    public string Url { get; set; } = "";

    /// <summary>Username/email (from CSV "username" column).</summary>
    public string Username { get; set; } = "";

    /// <summary>Plaintext password (from CSV "password" column).</summary>
    public string Password { get; set; } = "";

    /// <summary>Optional note (from CSV "note" column).</summary>
    public string Note { get; set; } = "";

    /// <summary>When this entry was created (UTC).</summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>When this entry was last updated (UTC).</summary>
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Unique ID for deduplication.</summary>
    [JsonIgnore]
    public string Key => $"{NormalizeUrl(Url)}|{Username}";

    public static string NormalizeUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        try
        {
            var uri = new Uri(url);
            return uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
        }
        catch
        {
            return url.Trim().ToLowerInvariant();
        }
    }

    public override string ToString() => $"{Name} ({Url}) - {Username}";
}
