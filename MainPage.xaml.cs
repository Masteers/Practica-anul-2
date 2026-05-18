using MauiApp1.ViewModels;

namespace MauiApp1.Views;

public partial class MainPage : ContentPage
{
    public MainPage(MusicPlayerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimateLayoutAsync();
    }

    private async Task AnimateLayoutAsync()
    {
        SidebarPanel.Opacity = 0;
        SidebarPanel.TranslationX = -18;

        ContentScrollView.Opacity = 0;
        ContentScrollView.TranslationY = 18;

        PlayerBar.Opacity = 0;
        PlayerBar.TranslationY = 20;

        await Task.WhenAll(
            SidebarPanel.FadeToAsync(1, 260, Easing.CubicOut),
            SidebarPanel.TranslateToAsync(0, 0, 260, Easing.CubicOut),
            ContentScrollView.FadeToAsync(1, 320, Easing.CubicOut),
            ContentScrollView.TranslateToAsync(0, 0, 320, Easing.CubicOut),
            PlayerBar.FadeToAsync(1, 320, Easing.CubicOut),
            PlayerBar.TranslateToAsync(0, 0, 320, Easing.CubicOut));
    }
}
