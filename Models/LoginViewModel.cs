using System.Windows.Input;
using MauiApp1.Services;

namespace MauiApp1.ViewModels;

public class LoginViewModel : BindableObject
{
    private readonly AuthService _authService;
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

    public LoginViewModel(AuthService authService)
    {
        _authService = authService;
        LoginCommand = new Command(async () => await LoginAsync());
        GoToRegisterCommand = new Command(async () => await Shell.Current.GoToAsync("//register"));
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
        var user = await _authService.LoginAsync(Email, Password);
        IsBusy = false;

        if (user != null)
        {
            await SecureStorage.SetAsync("user_id", user.Id.ToString());
            await SecureStorage.SetAsync("user_name", user.Username);
            await Shell.Current.GoToAsync("//main");
        }
        else
        {
            ErrorMessage = "Email sau parolă incorecte.";
        }
    }
}