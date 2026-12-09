using System.Globalization;
using System.Text;
using EcoBrowse.Core.Passwords;

namespace EcoBrowse.Core.Passwords;

/// <summary>
/// Imports passwords from CSV files exported by Chromium-based browsers
/// (Cốc Cốc, Chrome, Edge, Brave, etc.) with format:
/// name,url,username,password,note
/// </summary>
public static class CsvPasswordImporter
{
    /// <summary>
    /// Result of an import operation.
    /// </summary>
    public sealed class ImportResult
    {
        public int TotalRows { get; set; }
        public int Imported { get; set; }
        public int SkippedEmpty { get; set; }
        public int SkippedDuplicate { get; set; }
        public int Errors { get; set; }
        public List<string> ErrorMessages { get; } = new();
        public List<PasswordEntry> Entries { get; } = new();

        public override string ToString()
            => $"Total: {TotalRows}, Imported: {Imported}, Skipped (empty): {SkippedEmpty}, Skipped (duplicate): {SkippedDuplicate}, Errors: {Errors}";
    }

    /// <summary>
    /// Imports passwords from a CSV file.
    /// </summary>
    /// <param name="csvPath">Path to the CSV file.</param>
    /// <param name="existingEntries">Existing entries for deduplication (can be null).</param>
    /// <returns>Import result with statistics and parsed entries.</returns>
    public static ImportResult Import(string csvPath, IEnumerable<PasswordEntry>? existingEntries = null)
    {
        var result = new ImportResult();
        var existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (existingEntries != null)
        {
            foreach (var e in existingEntries) existingKeys.Add(e.Key);
        }

        if (!File.Exists(csvPath))
        {
            result.Errors = 1;
            result.ErrorMessages.Add($"File not found: {csvPath}");
            return result;
        }

        try
        {
            using var reader = new StreamReader(csvPath, Encoding.UTF8);
            string? header = reader.ReadLine();
            
            // Validate header
            if (header is null)
            {
                result.Errors = 1;
                result.ErrorMessages.Add("Empty CSV file");
                return result;
            }

            var delimiter = DetectDelimiter(header);
            var expectedHeader = "name	url	username	password	note";
            var normalizedHeader = NormalizeHeader(header, delimiter);
            if (!normalizedHeader.Equals(expectedHeader, StringComparison.OrdinalIgnoreCase))
            {
                result.ErrorMessages.Add($"Warning: Unexpected CSV header. Expected: name,url,username,password,note. Got: {header.Trim()}");
            }

            string? line;
            int lineNumber = 1;
            while ((line = reader.ReadLine()) != null)
            {
                lineNumber++;
                result.TotalRows++;

                if (string.IsNullOrWhiteSpace(line))
                {
                    result.SkippedEmpty++;
                    continue;
                }

                var fields = ParseLine(line, delimiter);
                if (fields.Length < 4)
                {
                    result.Errors++;
                    result.ErrorMessages.Add($"Line {lineNumber}: Expected 5 columns, got {fields.Length}");
                    continue;
                }

                var entry = new PasswordEntry
                {
                    Name = fields[0]?.Trim() ?? "",
                    Url = fields[1]?.Trim() ?? "",
                    Username = fields[2]?.Trim() ?? "",
                    Password = fields[3]?.Trim() ?? "",
                    Note = fields.Length > 4 ? (fields[4]?.Trim() ?? "") : "",
                    CreatedUtc = DateTime.UtcNow,
                    UpdatedUtc = DateTime.UtcNow
                };

                // Validate required fields
                if (string.IsNullOrWhiteSpace(entry.Url) && string.IsNullOrWhiteSpace(entry.Username))
                {
                    result.SkippedEmpty++;
                    continue;
                }

                // Deduplicate
                if (existingKeys.Contains(entry.Key))
                {
                    result.SkippedDuplicate++;
                    continue;
                }

                existingKeys.Add(entry.Key);
                result.Entries.Add(entry);
                result.Imported++;
            }
        }
        catch (Exception ex)
        {
            result.Errors++;
            result.ErrorMessages.Add($"Parse error: {ex.Message}");
        }

        return result;
    }

    private static char DetectDelimiter(string header)
    {
        // Cốc Cốc/Chromium export commonly uses comma, but support tab/semicolon too.
        int commas = header.Count(c => c == ',');
        int tabs = header.Count(c => c == '\t');
        int semis = header.Count(c => c == ';');
        if (tabs >= commas && tabs >= semis && tabs > 0) return '\t';
        if (semis >= commas && semis > tabs && semis > 0) return ';';
        return ',';
    }

    private static string NormalizeHeader(string header, char delimiter)
    {
        return string.Join("\t", ParseLine(header, delimiter).Select(x => (x ?? "").Trim().ToLowerInvariant()));
    }

    /// <summary>
    /// Parses a single CSV line handling quoted fields and escaped quotes.
    /// </summary>
    private static string[] ParseLine(string line, char delimiter)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == delimiter && !inQuotes)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        fields.Add(field.ToString());
        return fields.ToArray();
    }

    /// <summary>
    /// Exports passwords to CSV format compatible with Chromium browsers.
    /// </summary>
    public static void Export(string csvPath, IEnumerable<PasswordEntry> entries)
    {
        using var writer = new StreamWriter(csvPath, false, Encoding.UTF8);
        writer.WriteLine("name,url,username,password,note");

        foreach (var entry in entries)
        {
            writer.WriteLine($"{EscapeCsv(entry.Name)},{EscapeCsv(entry.Url)},{EscapeCsv(entry.Username)},{EscapeCsv(entry.Password)},{EscapeCsv(entry.Note)}");
        }
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        
        bool needsQuotes = value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r');
        var escaped = value.Replace("\"", "\"\"");
        
        return needsQuotes ? $"\"{escaped}\"" : escaped;
    }
}
