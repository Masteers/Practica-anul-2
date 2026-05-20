using System.Windows.Input;
using MauiApp1.Services;

namespace MauiApp1.ViewModels;

public class AuthViewModel : BindableObject
{
    private readonly AuthService _authService;
    private readonly AppSessionService _appSessionService;
    private string _email = string.Empty;
    private string _password = string.Empty;
    private bool _isBusy;
    private string _errorMessage = string.Empty;

    public string Email
    {
        get => _email;
        set { _email = value; OnPropertyChanged(); }
    }

    public string Password
    {
        get => _password;
        set { _password = value; OnPropertyChanged(); }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set { _isBusy = value; OnPropertyChanged(); }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set { _errorMessage = value; OnPropertyChanged(); }
    }

    public ICommand LoginCommand { get; }
    public ICommand GoToRegisterCommand { get; }
    public ICommand ContinueAsGuestCommand { get; }

    public AuthViewModel(AuthService authService, AppSessionService appSessionService)
    {
        _authService = authService;
        _appSessionService = appSessionService;
        LoginCommand = new Command(async () => await LoginAsync());
        GoToRegisterCommand = new Command(async () => await Shell.Current.GoToAsync("//register"));
        ContinueAsGuestCommand = new Command(async () =>
        {
            _appSessionService.ContinueAsGuest();
            await Shell.Current.GoToAsync("//main");
        });
    }

    private async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Completați emailul și parola.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var user = await _authService.LoginAsync(Email, Password);
            if (user != null)
            {
                _appSessionService.SignIn(user);
                await SecureStorage.SetAsync("user_id", user.Id.ToString());
                await SecureStorage.SetAsync("user_name", user.Username);
                await Shell.Current.GoToAsync("//main");
            }
            else
            {
                ErrorMessage = "Email sau parolă incorecte.";   
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
