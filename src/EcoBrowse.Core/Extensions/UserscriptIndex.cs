using System.Text.RegularExpressions;

namespace EcoBrowse.Core.Extensions;

public sealed class Userscript
{
    public string Name { get; set; } = "userscript";
    public string FilePath { get; set; } = "";
    public List<string> Matches { get; } = new();
    public List<string> Excludes { get; } = new();
    public string RunAt { get; set; } = "document-idle";
    public string Code { get; set; } = "";

    public bool AppliesTo(string url)
    {
        if (Excludes.Any(p => UserscriptIndex.MatchesPattern(p, url))) return false;
        return Matches.Count == 0 || Matches.Any(p => UserscriptIndex.MatchesPattern(p, url));
    }
}

/// <summary>
/// Minimal userscript support (Tampermonkey fallback): reads *.user.js from a folder,
/// understands the standard metadata block, then injects matching scripts ourselves.
/// </summary>
public sealed class UserscriptIndex
{
    private static readonly Regex MetaLine = new(@"^\s*//\s*@(?<key>[\w-]+)\s+(?<value>.+?)\s*$", RegexOptions.Compiled);
    private static readonly Dictionary<string, Regex> PatternCache = new(StringComparer.Ordinal);

    public IReadOnlyList<Userscript> Scripts { get; }

    private UserscriptIndex(List<Userscript> scripts) => Scripts = scripts;

    public static UserscriptIndex Empty { get; } = new(new List<Userscript>());

    public static UserscriptIndex Load(string folder)
    {
        var list = new List<Userscript>();
        try
        {
            if (Directory.Exists(folder))
            {
                foreach (var file in Directory.EnumerateFiles(folder, "*.user.js", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        var script = Parse(File.ReadAllText(file));
                        if (script is not null)
                        {
                            script.FilePath = file;
                            list.Add(script);
                        }
                    }
                    catch
                    {
                        // One broken userscript must not break the rest.
                    }
                }
            }
        }
        catch
        {
            // ignore unreadable folders
        }

        return new UserscriptIndex(list);
    }

    public static Userscript? Parse(string text)
    {
        var script = new Userscript { Code = text };
        var inHeader = false;
        var sawHeader = false;
        var hasName = false;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Contains("==UserScript==", StringComparison.Ordinal))
            {
                inHeader = true;
                sawHeader = true;
                continue;
            }

            if (line.Contains("==/UserScript==", StringComparison.Ordinal)) break;
            if (!inHeader) continue;

            var m = MetaLine.Match(line);
            if (!m.Success) continue;

            var key = m.Groups["key"].Value.ToLowerInvariant();
            var value = m.Groups["value"].Value;

            switch (key)
            {
                case "name":
                    script.Name = value;
                    hasName = true;
                    break;
                case "match":
                case "include":
                    script.Matches.Add(value);
                    break;
                case "exclude":
                    script.Excludes.Add(value);
                    break;
                case "run-at":
                    script.RunAt = value;
                    break;
            }
        }

        if (!sawHeader && !text.Contains("==UserScript==", StringComparison.Ordinal)) return null;
        if (!hasName && script.Matches.Count == 0) return null;
        return script;
    }

    public IEnumerable<Userscript> Matching(string url) => Scripts.Where(s => s.AppliesTo(url));

    /// <summary>Matches Tampermonkey-style patterns such as "*://*.example.com/*".</summary>
    public static bool MatchesPattern(string pattern, string url)
    {
        if (string.IsNullOrWhiteSpace(pattern) || string.IsNullOrEmpty(url)) return false;

        Regex regex;
        lock (PatternCache)
        {
            if (!PatternCache.TryGetValue(pattern, out regex!))
            {
                var source = "^" + Regex.Escape(pattern).Replace(@"\*", ".*") + "$";
                regex = new Regex(source, RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                PatternCache[pattern] = regex;
            }
        }

        return regex.IsMatch(url);
    }
}
