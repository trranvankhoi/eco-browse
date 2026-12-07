namespace EcoBrowse.Core.Navigation;

/// <summary>
/// Built-in pages that live inside the app instead of on the web.
/// They are shown as native controls, so opening one costs no renderer process.
/// </summary>
public static class InternalPages
{
    public const string NewTab = "eco://newtab";

    public static bool IsNewTab(string? url) =>
        !string.IsNullOrWhiteSpace(url) &&
        string.Equals(url.Trim(), NewTab, StringComparison.OrdinalIgnoreCase);
}
