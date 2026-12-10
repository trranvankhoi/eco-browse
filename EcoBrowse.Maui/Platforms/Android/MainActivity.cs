using Android.App;
using Android.Content.PM;
using Android.OS;
using EcoBrowse.Maui.Services;

namespace EcoBrowse.Maui.Platforms.Android;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize)]
[IntentFilter(
    new[] { Intent.ActionView },
    Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataSchemes = new[] { "http", "https" })]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // Ghi log khởi động
        var storage = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
            .GetRequiredService<StorageService>(MauiProgram.CreateMauiApp().Services);
        storage.AppendLog("EcoBrowse Android starting");
    }

    public override void OnBackPressed()
    {
        // Nếu WebView có thể quay lại, xử lý ở MainPage
        base.OnBackPressed();
    }
}
