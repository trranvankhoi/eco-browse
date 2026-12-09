using EcoBrowse.Core.Extensions;
using EcoBrowse.Core.Settings;
using Microsoft.Web.WebView2.Core;

namespace EcoBrowse.Core;

public sealed class InstalledExtensionInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string FolderPath { get; init; } = "";
    public bool Enabled { get; set; }
}

/// <summary>
/// Thin wrapper over CoreWebView2Profile extension APIs plus our settings file.
/// Extensions are installed as unpacked folders (WebView2 has no store installer).
/// </summary>
public sealed class ExtensionManager
{
    private readonly AppSettings _settings;
    private CoreWebView2Profile? _profile;

    public ExtensionManager(AppSettings settings) => _settings = settings;

    public bool Ready => _profile is not null && _settings.ExtensionsEnabled;

    public void Attach(CoreWebView2Profile profile)
    {
        _profile = profile;
    }

    public async Task<IReadOnlyList<InstalledExtensionInfo>> LoadAsync()
    {
        var list = new List<InstalledExtensionInfo>();
        if (!Ready) return list;

        try
        {
            var extensions = await _profile!.GetBrowserExtensionsAsync();
            foreach (var extension in extensions)
            {
                var known = _settings.Extensions.FirstOrDefault(e =>
                    string.Equals(e.Id, extension.Id, StringComparison.OrdinalIgnoreCase));

                list.Add(new InstalledExtensionInfo
                {
                    Id = extension.Id,
                    Name = string.IsNullOrWhiteSpace(extension.Name) ? (known?.Name ?? extension.Id) : extension.Name,
                    FolderPath = known?.Path ?? "",
                    Enabled = extension.IsEnabled
                });
            }
        }
        catch (Exception ex) when (IsProfileDisposed(ex))
        {
            Log.Warn("Listing extensions failed: WebView2 profile disposed - " + ex.Message);
            throw new InvalidOperationException(
                "WebView2 profile đã bị đóng (ví dụ sau deep sleep). Hãy khởi động lại EcoBrowse để dùng extension.", ex);
        }
        catch (Exception ex)
        {
            Log.Error("Listing extensions failed", ex);
            throw new InvalidOperationException(
                "Không đọc được danh sách extension. Hãy bật ExtensionsEnabled trong ecobrowse.json rồi khởi động lại.", ex);
        }

        return list;
    }

    public async Task<InstalledExtensionInfo> InstallFromFolderAsync(string folderPath)
    {
        RequireReady();

        folderPath = Path.GetFullPath(folderPath);
        if (!File.Exists(Path.Combine(folderPath, "manifest.json")))
            throw new FileNotFoundException("Thư mục không chứa manifest.json: " + folderPath);

        dynamic? extension = null;
        try
        {
            extension = await _profile!.AddBrowserExtensionAsync(folderPath);
        }
        catch (Exception ex) when (IsProfileDisposed(ex))
        {
            Log.Warn("Install extension failed: WebView2 profile disposed - " + ex.Message);
            throw new InvalidOperationException(
                "WebView2 profile đã bị đóng (ví dụ sau deep sleep). Hãy khởi động lại EcoBrowse để cài extension.", ex);
        }

        var name = CrxInstaller.ReadExtensionName(folderPath, extension.Id);
        Remember(extension.Id, name, folderPath, extension.IsEnabled);

        if (_settings.Extensions.Count(e => e.Enabled) > _settings.MaxEnabledExtensions)
        {
            await extension.EnableAsync(false);

            var setting = _settings.Extensions.FirstOrDefault(e =>
                string.Equals(e.Id, extension.Id, StringComparison.OrdinalIgnoreCase));
            if (setting is not null)
            {
                setting.Enabled = false;
                SettingsStore.Save(AppPaths.SettingsFile, _settings);
            }
        }

        Log.Info($"Installed extension {name} ({extension.Id}) from {folderPath}");
        return new InstalledExtensionInfo
        {
            Id = extension.Id,
            Name = name,
            FolderPath = folderPath,
            Enabled = extension.IsEnabled
        };
    }

    public async Task<InstalledExtensionInfo> InstallFromStoreAsync(string extensionId, IProgress<string>? progress = null)
    {
        RequireReady();
        progress?.Report("Đang tải gói extension…");

        var folder = await CrxInstaller.InstallFromStoreAsync(extensionId, AppPaths.ExtensionsDir);
        progress?.Report("Đang đăng ký với WebView2…");

        return await InstallFromFolderAsync(folder);
    }

    public async Task SetEnabledAsync(string extensionId, bool enabled)
    {
        RequireReady();

        dynamic extension = null!;
        try
        {
            extension = (await _profile!.GetBrowserExtensionsAsync())
                .FirstOrDefault(e => string.Equals(e.Id, extensionId, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException("Không tìm thấy extension " + extensionId);
        }
        catch (Exception ex) when (IsProfileDisposed(ex))
        {
            Log.Warn("Set extension enabled failed: WebView2 profile disposed - " + ex.Message);
            throw new InvalidOperationException(
                "WebView2 profile đã bị đóng (ví dụ sau deep sleep). Hãy khởi động lại EcoBrowse để quản lý extension.", ex);
        }

        await extension.EnableAsync(enabled);

        var setting = _settings.Extensions.FirstOrDefault(e =>
            string.Equals(e.Id, extensionId, StringComparison.OrdinalIgnoreCase));
        if (setting is not null)
        {
            setting.Enabled = enabled;
            SettingsStore.Save(AppPaths.SettingsFile, _settings);
        }
    }

    public async Task RemoveAsync(string extensionId)
    {
        RequireReady();

        dynamic? extension = null;
        try
        {
            extension = (await _profile!.GetBrowserExtensionsAsync())
                .FirstOrDefault(e => string.Equals(e.Id, extensionId, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (IsProfileDisposed(ex))
        {
            Log.Warn("Remove extension failed: WebView2 profile disposed - " + ex.Message);
            throw new InvalidOperationException(
                "WebView2 profile đã bị đóng (ví dụ sau deep sleep). Hãy khởi động lại EcoBrowse để quản lý extension.", ex);
        }

        if (extension is not null)
        {
            try
            {
                await extension.RemoveAsync();
            }
            catch (Exception ex)
            {
                Log.Warn("RemoveAsync failed: " + ex.Message);
            }
        }

        var setting = _settings.Extensions.FirstOrDefault(e =>
            string.Equals(e.Id, extensionId, StringComparison.OrdinalIgnoreCase));
        if (setting is not null)
        {
            _settings.Extensions.Remove(setting);
            SettingsStore.Save(AppPaths.SettingsFile, _settings);
        }

        try
        {
            var folder = Path.Combine(AppPaths.ExtensionsDir, extensionId);
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex)
        {
            Log.Warn("Could not delete extension folder: " + ex.Message);
        }
    }

    private void Remember(string id, string name, string folderPath, bool enabled)
    {
        var existing = _settings.Extensions.FirstOrDefault(e =>
            string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

        if (existing is null)
        {
            _settings.Extensions.Add(new ExtensionSetting
            {
                Id = id,
                Name = name,
                Path = folderPath,
                Enabled = enabled
            });
        }
        else
        {
            existing.Name = name;
            existing.Path = folderPath;
            existing.Enabled = enabled;
        }

        SettingsStore.Save(AppPaths.SettingsFile, _settings);
    }

    /// <summary>Kiểm tra xem exception có phải do WebView2 profile đã bị disposed hay không.</summary>
    private static bool IsProfileDisposed(Exception ex)
    {
        var msg = (ex.Message ?? "") + " " + (ex.InnerException?.Message ?? "");
        return msg.Contains("disposed", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("0x8007139F")
            || msg.Contains("not in the correct state", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("cannot be accessed after", StringComparison.OrdinalIgnoreCase);
    }

    private void RequireReady()
    {
        if (!_settings.ExtensionsEnabled)
            throw new InvalidOperationException(
                "Extension đang tắt. Đặt \"ExtensionsEnabled\": true trong ecobrowse.json rồi khởi động lại EcoBrowse.");

        if (_profile is null)
            throw new InvalidOperationException("WebView2 profile chưa sẵn sàng.");
    }
}
