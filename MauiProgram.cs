using Microsoft.Extensions.Logging;
using Plugin.Maui.Audio;
using MauiApp1.Services;
using MauiApp1.ViewModels;

namespace MauiApp1;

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
        string connectionString = "Server=(localdb)\\MSSQLLocalDB;Database=XtifyDB;Trusted_Connection=True;TrustServerCertificate=True;";
   

        builder.Services.AddSingleton(AudioManager.Current);
        builder.Services.AddSingleton<SongLibraryService>();
        builder.Services.AddSingleton(new DatabaseInitializer(connectionString));
        builder.Services.AddTransient<MusicPlayerViewModel>();
        builder.Services.AddTransient<MainPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        try
        {
            var dbInit = app.Services.GetRequiredService<DatabaseInitializer>();
            dbInit.InitializeAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DB init error: {ex.Message}");
        }

        return app;
    }
}   