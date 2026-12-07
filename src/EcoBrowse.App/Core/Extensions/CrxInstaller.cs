using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EcoBrowse.Core.Extensions;

/// <summary>
/// Downloads and installs a Chrome Web Store extension as an unpacked folder.
/// Validates the id, strips the CRX header and blocks zip path traversal.
/// </summary>
public static class CrxInstaller
{
    private const int MaxCrxBytes = 64 * 1024 * 1024;
    private const int MaxEntries = 20_000;
    private const long MaxExtractedBytes = 256L * 1024 * 1024;

    private static readonly Regex IdPattern = new("^[a-p]{32}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(90) };

    public static bool IsValidId(string? id) => id is not null && IdPattern.IsMatch(id.Trim());

    public static async Task<string> InstallFromStoreAsync(string extensionId, string destinationRoot, CancellationToken ct = default)
    {
        extensionId = (extensionId ?? "").Trim();
        if (!IsValidId(extensionId))
            throw new ArgumentException("Extension ID không hợp lệ: phải gồm đúng 32 ký tự a–p.");

        var url = "https://clients2.google.com/service/update2/crx?response=redirect" +
                  "&prodversion=131.0.0.0&acceptformat=crx2,crx3&x=id%3D" + extensionId + "%26uc";

        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var bytes = await ReadLimitedAsync(response.Content, MaxCrxBytes, ct).ConfigureAwait(false);
        if (bytes.Length < 1024) throw new InvalidDataException("Gói tải về quá nhỏ, có thể Extension ID không tồn tại.");

        return InstallFromCrxBytes(bytes, extensionId, destinationRoot);
    }

    public static string InstallFromCrxBytes(byte[] crx, string extensionId, string destinationRoot)
    {
        if (!IsValidId(extensionId)) throw new ArgumentException("Extension ID không hợp lệ.");

        var zip = StripCrxHeader(crx);
        var target = Path.Combine(destinationRoot, extensionId);

        if (Directory.Exists(target)) Directory.Delete(target, true);
        Directory.CreateDirectory(target);

        try
        {
            SafeExtractZip(zip, target);

            if (!File.Exists(Path.Combine(target, "manifest.json")))
                throw new InvalidDataException("Gói tải về không chứa manifest.json.");
        }
        catch
        {
            try
            {
                Directory.Delete(target, true);
            }
            catch
            {
                // best effort
            }

            throw;
        }

        return target;
    }

    private static async Task<byte[]> ReadLimitedAsync(HttpContent content, int maxBytes, CancellationToken ct)
    {
        await using var stream = await content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];

        int read;
        while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > maxBytes)
                throw new InvalidDataException("Gói extension lớn hơn giới hạn cho phép (64 MB).");

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    public static byte[] StripCrxHeader(byte[] data)
    {
        if (data.Length < 16 || data[0] != 'C' || data[1] != 'r' || data[2] != '2' || data[3] != '4')
            return data; // plain zip

        var version = BitConverter.ToUInt32(data, 4);
        int offset;

        if (version == 3)
        {
            offset = 12 + (int)BitConverter.ToUInt32(data, 8);
        }
        else
        {
            var publicKeyLength = (int)BitConverter.ToUInt32(data, 8);
            var signatureLength = (int)BitConverter.ToUInt32(data, 12);
            offset = 16 + publicKeyLength + signatureLength;
        }

        if (offset < 0 || offset >= data.Length)
            throw new InvalidDataException("CRX header bị hỏng.");

        return data[offset..];
    }

    public static string ReadExtensionName(string folderPath, string fallbackId)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folderPath, "manifest.json")));
            var root = doc.RootElement;

            if (!root.TryGetProperty("name", out var nameElement)) return fallbackId;

            var name = nameElement.GetString();
            if (string.IsNullOrWhiteSpace(name)) return fallbackId;

            var locale = root.TryGetProperty("default_locale", out var localeElement)
                ? localeElement.GetString()
                : null;

            // Most store extensions use "__MSG_extName__" plus a _locales folder.
            return ResolveLocalizedMessage(name!, folderPath, locale) ?? name!;
        }
        catch
        {
            // fall through to id
        }

        return fallbackId;
    }

    /// <summary>
    /// Turns "__MSG_key__" into the matching entry of _locales/&lt;locale&gt;/messages.json.
    /// Returns null when the value is not a message placeholder or cannot be found.
    /// </summary>
    private static string? ResolveLocalizedMessage(string value, string folderPath, string? defaultLocale)
    {
        if (value.StartsWith("__MSG_", StringComparison.Ordinal) && value.EndsWith("__", StringComparison.Ordinal))
        {
            var key = value[6..^2];
            if (key.Length == 0) return null;

            foreach (var locale in LocaleCandidates(folderPath, defaultLocale))
            {
                var messages = Path.Combine(folderPath, "_locales", locale, "messages.json");
                if (!File.Exists(messages)) continue;

                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(messages));
                    if (!doc.RootElement.TryGetProperty(key, out var entry)) continue;

                    var text = entry.ValueKind == JsonValueKind.Object &&
                               entry.TryGetProperty("message", out var message)
                        ? message.GetString()
                        : entry.ValueKind == JsonValueKind.String
                            ? entry.GetString()
                            : null;

                    // Guard against a message that only points at another placeholder.
                    if (string.IsNullOrWhiteSpace(text) || text!.StartsWith("__MSG_", StringComparison.Ordinal))
                        continue;

                    return text;
                }
                catch
                {
                    // Bad messages.json: try the next locale.
                }
            }

            return null;
        }

        return value;
    }

    private static IEnumerable<string> LocaleCandidates(string folderPath, string? defaultLocale)
    {
        if (!string.IsNullOrWhiteSpace(defaultLocale))
        {
            yield return defaultLocale!;
            var underscore = defaultLocale!.IndexOf('_');
            if (underscore > 0) yield return defaultLocale[..underscore];
        }

        yield return "en";
        yield return "en_US";

        // Last resort: any locale present in the package.
        string[] dirs;
        try
        {
            dirs = Directory.GetDirectories(Path.Combine(folderPath, "_locales"));
        }
        catch
        {
            yield break;
        }

        foreach (var dir in dirs) yield return Path.GetFileName(dir);
    }

    private static void SafeExtractZip(byte[] zipBytes, string destination)
    {
        using var stream = new MemoryStream(zipBytes);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        if (archive.Entries.Count > MaxEntries)
            throw new InvalidDataException("Gói chứa quá nhiều tệp.");

        var root = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var total = 0L;
        var buffer = new byte[81920];

        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.FullName)) continue;

            var fullPath = Path.GetFullPath(Path.Combine(destination, entry.FullName));
            if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Gói chứa đường dẫn không an toàn: " + entry.FullName);

            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
            {
                Directory.CreateDirectory(fullPath);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

            using var input = entry.Open();
            using var output = File.Create(fullPath);

            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > MaxExtractedBytes)
                    throw new InvalidDataException("Gói giải nén vượt giới hạn an toàn (256 MB).");

                output.Write(buffer, 0, read);
            }
        }
    }
}
