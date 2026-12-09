using EcoBrowse.Core.AdBlock;
using EcoBrowse.Core.Extensions;
using EcoBrowse.Core.Memory;
using EcoBrowse.Core.Navigation;
using EcoBrowse.Core.Settings;
using EcoBrowse.Core.Tabs;

namespace EcoBrowse.Core.Tests;

/// <summary>
/// Dependency-free test runner so the logic can be verified on Linux (and in CI)
/// without pulling a test framework onto the build machine.
/// </summary>
internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static int Main()
    {
        TestHostBlockList();
        TestAdBlocker();
        TestTabs();
        TestSession();
        TestGovernor();
        TestUserscripts();
        TestSettingsNormalize();
        TestUrlNormalizer();

        Console.WriteLine();
        Console.WriteLine($"passed: {_passed}  failed: {_failed}");
        return _failed == 0 ? 0 : 1;
    }

    private static void TestHostBlockList()
    {
        var list = HostBlockList.FromLines(new[]
        {
            "# comment",
            "ads.example.com",
            "0.0.0.0 tracker.net",
            "127.0.0.1 doubleclick.net",
            "localhost",
            "not-a-domain",
            "",
            "  "
        });

        Check("blocklist.count", list.Count == 3, $"count={list.Count}");
        Check("blocklist.exact", list.Contains("ads.example.com"));
        Check("blocklist.subdomain", list.Contains("cdn.ads.example.com"));
        Check("blocklist.parent", list.Contains("a.b.c.doubleclick.net"));
        Check("blocklist.www", list.Contains("www.tracker.net"));
        Check("blocklist.case", list.Contains("ADS.EXAMPLE.COM"));
        Check("blocklist.port", list.Contains("ads.example.com:8080"));
        Check("blocklist.tld", !list.Contains("example.com"));
        Check("blocklist.miss", !list.Contains("example.org"));
        Check("blocklist.empty", !HostBlockList.Empty.Contains("ads.example.com"));
        Check("blocklist.empty-uri", !list.Contains(null));
    }

    private static void TestAdBlocker()
    {
        var list = HostBlockList.FromLines(new[] { "ads.example.com" });
        var blocker = new AdBlocker(list, enabled: true);

        Check("adblock.blocks", blocker.ShouldBlock("https://ads.example.com/banner.js?v=1"));
        Check("adblock.blocks-sub", blocker.ShouldBlock("http://x.ads.example.com/a.gif"));
        Check("adblock.allows", !blocker.ShouldBlock("https://example.com/index.html"));
        Check("adblock.ignores-non-http", !blocker.ShouldBlock("data:text/plain,hi"));
        Check("adblock.ignores-junk", !blocker.ShouldBlock("not a uri"));
        Check("adblock.counter", blocker.BlockedCount == 2, $"blocked={blocker.BlockedCount}");

        blocker.Enabled = false;
        Check("adblock.disabled", !blocker.ShouldBlock("https://ads.example.com/x.js"));
        blocker.Enabled = true;
        blocker.ResetCounters();
        Check("adblock.reset", blocker.BlockedCount == 0);
    }

    private static void TestTabs()
    {
        var tm = new TabManager();
        var a = tm.Open("https://a.test/");
        var b = tm.Open("https://b.test/");

        Check("tabs.count", tm.Tabs.Count == 2);
        Check("tabs.active", ReferenceEquals(tm.Active, b));
        Check("tabs.find", ReferenceEquals(tm.Find(a.Id), a));

        a.RecordNavigation("https://a.test/one");
        a.RecordNavigation("https://a.test/two");
        Check("tabs.history", a.History.Count == 3, $"count={a.History.Count}");
        Check("tabs.back", a.CanGoBack && a.StepBack() && a.Url == "https://a.test/one");
        Check("tabs.forward", a.CanGoForward && a.StepForward() && a.Url == "https://a.test/two");

        a.StepBack();
        a.RecordNavigation("https://a.test/three");
        Check("tabs.branch-dropped", a.History.Count == 3 && !a.CanGoForward, $"count={a.History.Count}");

        var activeBefore = tm.Active;
        tm.Activate(a);
        Check("tabs.activate", ReferenceEquals(tm.Active, a) && !ReferenceEquals(activeBefore, a));

        Check("tabs.close", tm.Close(b) && tm.Tabs.Count == 1);
        Check("tabs.close-missing", !tm.Close(b));
    }

    private static void TestSession()
    {
        var tm = new TabManager();
        tm.Open("https://one.test/");
        var two = tm.Open("https://two.test/");
        two.RecordNavigation("https://two.test/deep");

        var session = tm.ToSession();
        var restored = TabManager.FromSession(session, "https://home.test/");

        Check("session.tabs", restored.Tabs.Count == 2);
        Check("session.active", restored.Active?.Url == "https://two.test/deep", restored.Active?.Url ?? "null");
        Check("session.history", restored.Tabs[1].History.Count == 2);

        var fallback = TabManager.FromSession(new Session(), "https://home.test/");
        Check("session.fallback", fallback.Tabs.Count == 1 && fallback.Active?.Url == "https://home.test/");
    }

    private static void TestGovernor()
    {
        var settings = new AppSettings { MaxLiveViews = 5, MemoryBudgetMB = 900, IdleLowMemoryAfterSeconds = 60, DeepSleepAfterMinutes = 5 };
        var governor = new MemoryGovernor();
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        var calm = governor.Evaluate(settings, now, now, true, true, 5, 400);
        Check("gov.calm", calm.DesiredLiveViews == 5 && !calm.UseLowMemoryTarget && !calm.DeepSleep);

        var over = governor.Evaluate(settings, now, now, true, true, 5, 1200);
        Check("gov.shrink", over.DesiredLiveViews == 4 && over.UseLowMemoryTarget, over.Reason);

        var floor = governor.Evaluate(settings, now, now, true, true, 1, 4000);
        Check("gov.never-zero", floor.DesiredLiveViews >= 1, floor.DesiredLiveViews.ToString());

        var idle = governor.Evaluate(settings, now, now.AddSeconds(-90), true, false, 3, 400);
        Check("gov.idle-low", idle.UseLowMemoryTarget && idle.DesiredLiveViews == 5);

        var happy = governor.Evaluate(settings, now, now, true, true, 3, 850);
        Check("gov.near-budget", happy.UseLowMemoryTarget && happy.DesiredLiveViews == 5);

        var deep = governor.Evaluate(settings, now, now.AddMinutes(-10), false, false, 2, 300);
        Check("gov.deep-sleep", deep.DeepSleep && deep.DesiredLiveViews == 0);

        settings.AutoShrink = false;
        var noShrink = governor.Evaluate(settings, now, now, true, true, 5, 5000);
        Check("gov.autoshrink-off", noShrink.DesiredLiveViews == 5);
    }

    private static void TestUserscripts()
    {
        Check("users.any", UserscriptIndex.MatchesPattern("*://*/*", "https://example.com/x"));
        Check("users.host", UserscriptIndex.MatchesPattern("*://*.example.com/*", "https://a.example.com/x"));
        Check("users.host-miss", !UserscriptIndex.MatchesPattern("*://*.example.com/*", "https://example.org/x"));
        Check("users.path", UserscriptIndex.MatchesPattern("https://site.test/watch*", "https://site.test/watch?v=1"));
        Check("users.exact", UserscriptIndex.MatchesPattern("https://site.test/", "https://site.test/"));
        Check("users.case", UserscriptIndex.MatchesPattern("*://EXAMPLE.com/*", "https://example.com/"));

        const string script = """
            // ==UserScript==
            // @name        Test Script
            // @match       *://*.example.com/*
            // @exclude     *://private.example.com/*
            // @run-at      document-end
            // ==/UserScript==
            console.log("hi");
            """;

        var parsed = UserscriptIndex.Parse(script);
        Check("users.parse", parsed is not null);
        Check("users.name", parsed?.Name == "Test Script");
        Check("users.matches", parsed?.Matches.Count == 1);
        Check("users.applies", parsed!.AppliesTo("https://a.example.com/page"));
        Check("users.excluded", !parsed.AppliesTo("https://private.example.com/page"));
        Check("users.not-applicable", !parsed.AppliesTo("https://other.org/"));

        Check("users.no-header", UserscriptIndex.Parse("console.log(1)") is null);
    }

    private static void TestSettingsNormalize()
    {
        var s = new AppSettings { MaxLiveViews = 99, MemoryBudgetMB = 1, MaxEnabledExtensions = -5, SearchUrl = " " };
        s.Normalize();

        Check("settings.max-live", s.MaxLiveViews == 8, s.MaxLiveViews.ToString());
        Check("settings.budget", s.MemoryBudgetMB == 200, s.MemoryBudgetMB.ToString());
        Check("settings.ext-max", s.MaxEnabledExtensions == 0, s.MaxEnabledExtensions.ToString());
        Check("settings.search", s.SearchUrl.StartsWith("https://"));
        Check("settings.home-default", new AppSettings().HomePage == InternalPages.NewTab);

        var legacy = new AppSettings { HomePage = "https://duckduckgo.com/" };
        legacy.MigrateLegacyDefaults();
        Check("settings.home-migrate", legacy.HomePage == InternalPages.NewTab);

        var custom = new AppSettings { HomePage = "https://example.com/" };
        custom.MigrateLegacyDefaults();
        Check("settings.home-custom", custom.HomePage == "https://example.com/");
    }

    private static void TestUrlNormalizer()
    {
        const string search = "https://duckduckgo.com/?q=";
        const string home = "https://duckduckgo.com/";

        Check("url.https", UrlNormalizer.Normalize("https://example.com/a?b=1", search, home) == "https://example.com/a?b=1");
        Check("url.host", UrlNormalizer.Normalize("example.com", search, home) == "https://example.com");
        Check("url.host-path", UrlNormalizer.Normalize("example.com/x", search, home) == "https://example.com/x");
        Check("url.localhost", UrlNormalizer.Normalize("localhost:8080", search, home) == "http://localhost:8080");
        Check("url.host-port", UrlNormalizer.Normalize("example.com:8443/x", search, home) == "https://example.com:8443/x");
        Check("url.ip", UrlNormalizer.Normalize("192.168.1.1", search, home) == "http://192.168.1.1");
        Check("url.private-ip", UrlNormalizer.Normalize("10.0.0.5/admin", search, home) == "http://10.0.0.5/admin");
        Check("url.public-ip", UrlNormalizer.Normalize("8.8.8.8", search, home) == "https://8.8.8.8");
        Check("url.ipv6-loopback", UrlNormalizer.Normalize("[::1]:8080", search, home) == "http://[::1]:8080");
        Check("url.ipv6-public", UrlNormalizer.Normalize("[2001:4860:4860::8888]", search, home) == "https://[2001:4860:4860::8888]");
        Check("url.https-upgrade", UrlNormalizer.Normalize("http://example.com/x", search, home, httpsOnly: true) == "https://example.com/x");
        Check("url.https-no-local", UrlNormalizer.Normalize("http://localhost:3000/x", search, home, httpsOnly: true) == "http://localhost:3000/x");
        Check("url.https-host", UrlNormalizer.Normalize("example.com", search, home, httpsOnly: true) == "https://example.com");
        Check("url.scheme-relative", UrlNormalizer.Normalize("//example.com/", search, home) == "https://example.com/");
        Check("url.file", UrlNormalizer.Normalize("file:///C:/test.html", search, home).StartsWith("file:///"));
        Check("url.about", UrlNormalizer.Normalize("about:blank", search, home) == "about:blank");
        Check("url.extension", UrlNormalizer.Normalize("chrome-extension://abc/popup.html", search, home).StartsWith("chrome-extension://"));

        var localFile = Path.Combine(Path.GetTempPath(), "ecobrowse-url-" + Guid.NewGuid().ToString("N") + ".html");
        File.WriteAllText(localFile, "test");
        try
        {
            Check("url.local-file", UrlNormalizer.Normalize(localFile, search, home).StartsWith("file://"));
        }
        finally
        {
            File.Delete(localFile);
        }

        // Security: active-content schemes must never be navigated to directly.
        Check("url.javascript", UrlNormalizer.Normalize("javascript:alert(1)", search, home).StartsWith(search));
        Check("url.data", UrlNormalizer.Normalize("data:text/html,<script>x</script>", search, home).StartsWith(search));
        Check("url.custom", UrlNormalizer.Normalize("ms-settings:privacy", search, home).StartsWith(search));
        Check("url.javascript-slash", UrlNormalizer.Normalize("javascript://alert.com/x", search, home).StartsWith(search));

        Check("url.search", UrlNormalizer.Normalize("hello world", search, home).StartsWith(search + "hello%20world"));
        Check("url.empty", UrlNormalizer.Normalize("   ", search, home) == home);
        Check("url.null", UrlNormalizer.Normalize(null, search, home) == home);
        Check("url.trailing-dot", UrlNormalizer.Normalize("example.", search, home).StartsWith(search));

        // Built-in new tab page: not a web scheme, but handled before the allowlist.
        Check("url.newtab", UrlNormalizer.Normalize("eco://newtab", search, home) == InternalPages.NewTab);
        Check("url.newtab-case", UrlNormalizer.Normalize("ECO://NEWTAB", search, home) == InternalPages.NewTab);
        Check("url.newtab-spaces", UrlNormalizer.Normalize("  eco://newtab  ", search, home) == InternalPages.NewTab);
        Check("url.newtab-empty-home", UrlNormalizer.Normalize("", search, InternalPages.NewTab) == InternalPages.NewTab);
        Check("url.newtab-other-eco", UrlNormalizer.Normalize("eco://settings", search, home) == InternalPages.Settings);
        Check("internal.newtab", InternalPages.IsNewTab(InternalPages.NewTab));
        Check("internal.not-web", !InternalPages.IsNewTab("https://example.com/"));
        Check("internal.not-null", !InternalPages.IsNewTab(null));
    }

    private static void Check(string name, bool ok, string? detail = null)
    {
        if (ok)
        {
            _passed++;
            Console.WriteLine($"  ok   {name}");
        }
        else
        {
            _failed++;
            Console.WriteLine($"  FAIL {name}{(detail is null ? "" : $"  ({detail})")}");
        }
    }
}
