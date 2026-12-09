namespace EcoBrowse.Core.Navigation;

/// <summary>
/// Built-in pages that live inside the app instead of on the web.
/// They are shown as native controls, so opening one costs no renderer process.
/// </summary>
public static class InternalPages
{
    public const string NewTab = "eco://newtab";
    public const string Settings = "eco://settings";
    public const string Bookmarks = "eco://bookmarks";
    public const string History = "eco://history";
    public const string Downloads = "eco://downloads";
    public const string Extensions = "eco://extensions";
    public const string Passwords = "eco://passwords";

    public static bool IsNewTab(string? url) =>
        !string.IsNullOrWhiteSpace(url) &&
        string.Equals(url.Trim(), NewTab, StringComparison.OrdinalIgnoreCase);

    public static bool IsInternal(string? url) =>
        !string.IsNullOrWhiteSpace(url) &&
        (url.Trim().StartsWith("eco://", StringComparison.OrdinalIgnoreCase));
}
