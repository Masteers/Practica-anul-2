using MauiApp1.Services;
using MauiApp1.ViewModels;
using MauiApp1.Views;
using Microsoft.Extensions.Logging;
using Plugin.Maui.Audio;

namespace MauiApp1;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .AddAudio()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        const string connectionString = "Server=CRAZYDIGAH;Database=XtifyDB;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;";

        builder.Services.AddSingleton(new DatabaseInitializer(connectionString));
        builder.Services.AddSingleton(new AuthService(connectionString));
        builder.Services.AddSingleton(new XtifyDataService(connectionString));
        builder.Services.AddSingleton<AppSessionService>();
        builder.Services.AddSingleton<CommunityService>();
        builder.Services.AddSingleton<SongLibraryService>();
        builder.Services.AddSingleton<MusicPlayerViewModel>();
        builder.Services.AddTransient<AuthViewModel>();
        builder.Services.AddTransient<RegisterViewModel>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<RegisterPage>();
        builder.Services.AddTransient<MainPage>();
        builder.Services.AddTransient<FeedPage>();
        builder.Services.AddTransient<LibraryPage>();
        builder.Services.AddTransient<LikesPage>();
        builder.Services.AddTransient<PlaylistsPage>();
        builder.Services.AddTransient<AlbumsPage>();
        builder.Services.AddTransient<ArtistsPage>();
        builder.Services.AddTransient<SettingsPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        Task.Run(async () =>
        {
            try
            {
                await app.Services.GetRequiredService<DatabaseInitializer>().InitializeAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"DB init error: {ex.Message}");
            }
        });

        return app;
    }
}
