using System.Security.Cryptography;
using System.Text;
using EcoBrowse.Core.Settings;
using EcoBrowse.UI;

namespace EcoBrowse;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            AppPaths.EnsureDirectories();

            // Two processes must never share one WebView2 user data folder: Chromium
            // rejects it or corrupts the profile. One instance per data directory.
            using var instance = new Mutex(true, InstanceMutexName(), out var isFirstInstance);
            if (!isFirstInstance)
            {
                MessageBox.Show(
                    "EcoBrowse đang chạy.\n\n" +
                    "Dùng Ctrl+Shift+N để mở cửa sổ riêng tư, hoặc đóng cửa sổ hiện tại trước.",
                    "EcoBrowse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            AppPaths.CleanupStalePrivateProfiles();

            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            Application.ThreadException += (_, e) => Log.Error("UI thread exception", e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("Unhandled exception", e.ExceptionObject as Exception);

            var settings = SettingsStore.Load(AppPaths.SettingsFile);
            ThemeManager.Apply(settings.ThemeMode);
            var inPrivate = args.Any(a => string.Equals(a, "--private", StringComparison.OrdinalIgnoreCase));

            var benchTabs = 0;
            var benchArg = args.FirstOrDefault(a =>
                a.StartsWith("--bench-tabs=", StringComparison.OrdinalIgnoreCase));
            if (benchArg is not null)
                int.TryParse(benchArg["--bench-tabs=".Length..], out benchTabs);

            // Any non-switch argument is passed through the same normalizer as the
            // address bar, so "example.com", a full URL, or a local path all work.
            var startUrl = args.FirstOrDefault(a => !a.StartsWith('-') && a.Length > 0);

            Log.Info("EcoBrowse starting. private=" + inPrivate + " url=" + (startUrl ?? "<none>"));

            Application.Run(new MainForm(settings, inPrivate, startUrl, benchTabs));
            return 0;
        }
        catch (Exception ex)
        {
            Log.Error("Fatal startup error", ex);
            try
            {
                MessageBox.Show(
                    "EcoBrowse không thể khởi động:\n\n" + ex.Message +
                    "\n\nChi tiết: " + AppPaths.LogFile +
                    "\n\nLưu ý: cần Microsoft Edge WebView2 Runtime (có sẵn trên Windows 10/11).",
                    "EcoBrowse", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
                // nothing else we can do
            }

            return 1;
        }
    }

    /// <summary>
    /// One mutex per data folder, so the benchmark's isolated profile can run while a
    /// normal window is open, but two windows can never share the same profile.
    /// </summary>
    private static string InstanceMutexName()
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(AppPaths.DataDir.ToLowerInvariant()));
        return "EcoBrowse-" + Convert.ToHexString(bytes)[..16];
    }
}
