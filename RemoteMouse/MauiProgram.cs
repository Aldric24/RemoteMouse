using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using RemoteMouse.Services;
using RemoteMouse.Views;

namespace RemoteMouse
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiCommunityToolkit()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            // Register services as singletons — one instance shared across
            // all pages for the lifetime of the app
            builder.Services.AddSingleton<DiscoveryService>();
            builder.Services.AddSingleton<TcpMouseService>();

            // Register pages for dependency injection
            builder.Services.AddTransient<DiscoveryPage>();
            builder.Services.AddTransient<TouchpadPage>();

#if DEBUG
            builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
