using System.CommandLine;
using EcoBrowse.Core.Passwords;

namespace EcoBrowse.Tools;

/// <summary>
/// CLI tool for importing/exporting passwords from CSV (Chromium format).
/// Usage: 
///   EcoBrowse.PasswordTool import --csv passwords.csv --store passwords.json
///   EcoBrowse.PasswordTool export --store passwords.json --csv exported.csv
/// </summary>
internal static class PasswordCsvTool
{
    public static int Main(string[] args)
    {
        var csvOption = new Option<FileInfo?>("--csv", "CSV file path");
        var storeOption = new Option<FileInfo?>("--store", "Password store JSON file (default: %LOCALAPPDATA%/EcoBrowse/Passwords/passwords.json)");
        var formatOption = new Option<string>("--format", "CSV format: chromium (default)") { IsRequired = false };

        var importCommand = new Command("import", "Import passwords from CSV")
        {
            csvOption, storeOption, formatOption
        };
        importCommand.SetHandler(Import, csvOption, storeOption, formatOption);

        var exportCommand = new Command("export", "Export passwords to CSV")
        {
            csvOption, storeOption
        };
        exportCommand.SetHandler(Export, csvOption, storeOption);

        var rootCommand = new RootCommand("EcoBrowse Password CSV Tool")
        {
            importCommand, exportCommand
        };

        return rootCommand.Invoke(args);
    }

    private static void Import(FileInfo? csv, FileInfo? store, string? format)
    {
        if (csv is null || !csv.Exists)
        {
            Console.Error.WriteLine($"Error: CSV file not found: {csv?.FullName}");
            return;
        }

        var storePath = store?.FullName
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EcoBrowse", "Passwords", "passwords.json");
        var storeObj = new PasswordStore(storePath);

        var existing = storeObj.Entries;
        var result = CsvPasswordImporter.Import(csv.FullName, existing);

        if (result.Imported > 0)
        {
            storeObj.UpsertRange(result.Entries);
            storeObj.Save();
        }

        Console.WriteLine($"Store: {storePath}");
        Console.WriteLine($"Imported: {result.Imported}");
        Console.WriteLine($"Skipped (empty): {result.SkippedEmpty}");
        Console.WriteLine($"Skipped (duplicate): {result.SkippedDuplicate}");
        Console.WriteLine($"Errors: {result.Errors}");
        
        foreach (var err in result.ErrorMessages)
        {
            Console.Error.WriteLine($"  {err}");
        }
    }

    private static void Export(FileInfo? csv, FileInfo? store)
    {
        var storePath = store?.FullName
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EcoBrowse", "Passwords", "passwords.json");
        
        if (!File.Exists(storePath))
        {
            Console.Error.WriteLine($"Error: Store file not found: {storePath}");
            return;
        }

        var storeObj = new PasswordStore(storePath);
        var entries = storeObj.Entries;
        
        var csvPath = csv?.FullName ?? Path.Combine(AppContext.BaseDirectory, "exported_passwords.csv");
        CsvPasswordImporter.Export(csvPath, entries);
        
        Console.WriteLine($"Exported {entries.Count} entries to: {csvPath}");
    }
}
