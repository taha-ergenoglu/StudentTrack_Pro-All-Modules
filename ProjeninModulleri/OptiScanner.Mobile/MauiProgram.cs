using Microsoft.Extensions.Logging;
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
            builder.Services.AddSingleton<PendingScanStore>();
            builder.Services.AddTransient<MainPage>();

#if DEBUG
            builder.Logging.AddDebug();
#endif
            builder.Services.AddSingleton<PendingScanStore>();// AddSingleton ile uygulama çalıştığı sürece bellekte sadece tek bri PendingScanStore nesnsi üretilir
            builder.Services.AddTransient<MainPage>();//Bu servisi kullanacak sayfaları kaydet (Her açıldığında yeni sayfa oluşturulur)
            return builder.Build();
        }
    }
}
