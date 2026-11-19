using Microsoft.Extensions.Logging;
using ProjectTrust.App.Services;

namespace ProjectTrust.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("DarkerGrotesque-Medium.ttf", "BodyMedium");
                fonts.AddFont("DarkerGrotesque-ExtraBold.ttf", "BodyBold");
                fonts.AddFont("Anton-Regular.ttf", "Anton");
                fonts.AddFont("CourierPrime-Regular.ttf", "TypeRegular");
                fonts.AddFont("CourierPrime-Bold.ttf", "TypeBold");
                fonts.AddFont("SpecialElite-Regular.ttf", "Stamp");
                fonts.AddFont("Doto-Bold.ttf", "Doto");
            });

        builder.Services.AddSingleton<GameClient>();

#if DEBUG
        builder.Logging.AddDebug();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Demo.DevLog.Write("CRASH " + e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) => Demo.DevLog.Write("UNOBSERVED " + e.Exception);
#endif
        return builder.Build();
    }
}
