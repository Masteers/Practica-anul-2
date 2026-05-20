using System.Text.RegularExpressions;
using System.Windows.Input;
using MauiApp1.Services;

namespace MauiApp1.ViewModels;

public class RegisterViewModel : BindableObject
{
    private readonly AuthService _authService;
    private string _fullName = string.Empty;
    private string _username = string.Empty;
    private string _email = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private bool _isArtistRegistration;
    private bool _isBusy;
    private string _errorMessage = string.Empty;

    public string FullName { get => _fullName; set { _fullName = value; OnPropertyChanged(); } }
    public string Username { get => _username; set { _username = value; OnPropertyChanged(); } }
    public string Email { get => _email; set { _email = value; OnPropertyChanged(); } }
    public string Password { get => _password; set { _password = value; OnPropertyChanged(); } }
    public string ConfirmPassword { get => _confirmPassword; set { _confirmPassword = value; OnPropertyChanged(); } }
    public bool IsArtistRegistration { get => _isArtistRegistration; set { _isArtistRegistration = value; OnPropertyChanged(); } }
    public bool IsBusy { get => _isBusy; set { _isBusy = value; OnPropertyChanged(); } }
    public string ErrorMessage { get => _errorMessage; set { _errorMessage = value; OnPropertyChanged(); } }

    public ICommand RegisterCommand { get; }
    public ICommand GoToLoginCommand { get; }

    public RegisterViewModel(AuthService authService)
    {
        _authService = authService;
        RegisterCommand = new Command(async () => await RegisterAsync());
        GoToLoginCommand = new Command(async () => await Shell.Current.GoToAsync("//login"));
    }

    private async Task RegisterAsync()
    {
        if (string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(Username) ||
            string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Toate campurile sunt obligatorii.";
            return;
        }

        if (FullName.Trim().Length < 3)
        {
            ErrorMessage = "Numele complet trebuie sa aiba cel putin 3 caractere.";
            return;
        }

        if (Username.Trim().Length < 3)
        {
            ErrorMessage = "Username-ul trebuie sa aiba cel putin 3 caractere.";
            return;
        }

        if (!Regex.IsMatch(Email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        {
            ErrorMessage = "Email invalid.";
            return;
        }

        if (Password.Length < 6)
        {
            ErrorMessage = "Parola trebuie sa aiba cel putin 6 caractere.";
            return;
        }

        if (Password != ConfirmPassword)
        {
            ErrorMessage = "Parolele nu coincid.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var success = await _authService.RegisterAsync(
                FullName.Trim(),
                Username.Trim(),
                Email.Trim(),
                Password,
                IsArtistRegistration);

            if (success)
            {
                await Shell.Current.GoToAsync("//login");
            }
            else
            {
                ErrorMessage = "Emailul sau numele de utilizator exista deja.";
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
