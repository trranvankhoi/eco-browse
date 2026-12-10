using EcoBrowse.Maui.Services;
using EcoBrowse.Core.Settings;

namespace EcoBrowse.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // Đăng ký services (giữ nguyên logic từ EcoBrowse.Core)
        builder.Services.AddSingleton<AppSettings>(sp =>
        {
            var settings = new AppSettings();
            settings.Normalize();
            return settings;
        });
        builder.Services.AddSingleton<WebViewService>();
        builder.Services.AddSingleton<AdBlockService>();
        builder.Services.AddSingleton<StorageService>();

        return builder.Build();
    }
}
