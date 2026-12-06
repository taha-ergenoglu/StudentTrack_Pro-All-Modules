using Microsoft.Extensions.Logging;
using OptiScanner.Mobile.Pages;
using OptiScanner.Mobile.Services;

namespace OptiScanner.Mobile
{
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

#if DEBUG
            builder.Logging.AddDebug();
#endif

            builder.Services.AddSingleton<PendingScanStore>();
            builder.Services.AddSingleton<IStudentTrackingApiService, StudentTrackingApiService>();
            builder.Services.AddSingleton<IOmrSyncService, OmrSyncService>();
            builder.Services.AddSingleton<MainPage>();
            builder.Services.AddTransient<PendingScansPage>();
            builder.Services.AddTransient<ManualReviewPage>();

            return builder.Build();
        }
    }
}
