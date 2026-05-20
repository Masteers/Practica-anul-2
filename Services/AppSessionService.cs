using System.Text.Json;
using MauiApp1.Models;

namespace MauiApp1.Services;

public class AppSessionService
{
    private const string ThemePreferenceKey = "xtify_theme";
    private const string SessionPreferenceKey = "xtify_session";

    public event EventHandler? SessionChanged;
    public event EventHandler? ThemeChanged;

    public User? CurrentUser { get; private set; }

    public AppTheme CurrentTheme
    {
        get
        {
            var value = Preferences.Get(ThemePreferenceKey, "Dark");
            return Enum.TryParse<AppTheme>(value, out var theme) ? theme : AppTheme.Dark;
        }
    }

    public AppSessionService()
    {
        ApplyTheme(CurrentTheme);
        LoadSession();
    }

    public bool IsLoggedIn => CurrentUser != null;

    public void SignIn(User user)
    {
        CurrentUser = user;
        SaveSession();
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ContinueAsGuest()
    {
        CurrentUser = new User
        {
            Id = -1,
            FullName = "Guest Listener",
            Username = "guest",
            Email = "guest@xtify.local",
            Bio = "Listening privately on Xtify.",
            IsActive = true
        };

        SaveSession();
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Logout()
    {
        CurrentUser = null;
        Preferences.Remove(SessionPreferenceKey);
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetTheme(AppTheme theme)
    {
        Preferences.Set(ThemePreferenceKey, theme.ToString());
        ApplyTheme(theme);
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateProfile(User user)
    {
        CurrentUser = user;
        SaveSession();
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyTheme(AppTheme theme)
    {
        if (Application.Current == null)
            return;

        Application.Current.UserAppTheme = theme;

        var resources = Application.Current.Resources;
        if (theme == AppTheme.Light)
        {
            resources["Primary"] = Color.FromArgb("#2563EB");
            resources["Background"] = Color.FromArgb("#FFFFFF");
            resources["Surface"] = Color.FromArgb("#FFFFFF");
            resources["SidebarBackground"] = Color.FromArgb("#FFFFFF");
            resources["CardBackground"] = Color.FromArgb("#FFFFFF");
            resources["MutedPanel"] = Color.FromArgb("#F3F7FD");
            resources["OnSurface"] = Color.FromArgb("#0F172A");
            resources["SecondaryText"] = Color.FromArgb("#475569");
            resources["PrimaryButtonBackground"] = Color.FromArgb("#FFFFFF");
            resources["PrimaryButtonText"] = Color.FromArgb("#0F172A");
            return;
        }

        resources["Primary"] = Color.FromArgb("#2563EB");
        resources["Background"] = Color.FromArgb("#0B1120");
        resources["Surface"] = Color.FromArgb("#111827");
        resources["SidebarBackground"] = Color.FromArgb("#111827");
        resources["CardBackground"] = Color.FromArgb("#111827");
        resources["MutedPanel"] = Color.FromArgb("#1F2937");
        resources["OnSurface"] = Color.FromArgb("#FFFFFF");
        resources["SecondaryText"] = Color.FromArgb("#94A3B8");
        resources["PrimaryButtonBackground"] = Color.FromArgb("#2563EB");
        resources["PrimaryButtonText"] = Color.FromArgb("#FFFFFF");
    }

    private void LoadSession()
    {
        var json = Preferences.Get(SessionPreferenceKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
            return;

        CurrentUser = JsonSerializer.Deserialize<User>(json);
    }

    private void SaveSession()
    {
        if (CurrentUser == null)
            return;

        Preferences.Set(SessionPreferenceKey, JsonSerializer.Serialize(CurrentUser));
    }
}
