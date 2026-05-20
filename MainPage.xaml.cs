using System.ComponentModel;
using MauiApp1.ViewModels;

namespace MauiApp1.Views;

public partial class MainPage : ContentPage
{
    private readonly Dictionary<string, Button> _sectionButtons;
    private CancellationTokenSource? _marqueeCancellation;

    public MainPage(MusicPlayerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;

        _sectionButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase)
        {
            ["Home"] = HomeButton,
            ["Feed"] = FeedButton,
            ["Library"] = LibraryButton,
            ["Likes"] = LikesButton,
            ["Playlists"] = PlaylistsButton,
            ["Albums"] = AlbumsButton,
            ["Artists"] = ArtistsButton,
            ["Settings"] = SettingsButton
        };

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (BindingContext is not MusicPlayerViewModel viewModel)
            return;

        UpdateSectionButtons(viewModel.CurrentSection, false);
        await UpdateNowPlayingAnimationAsync(viewModel);

        if (viewModel.EnableAnimations)
            await AnimateLayoutAsync();
        else
            ResetLayoutVisuals();
    }

    protected override void OnDisappearing()
    {
        _marqueeCancellation?.Cancel();
        base.OnDisappearing();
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

    private void ResetLayoutVisuals()
    {
        SidebarPanel.Opacity = 1;
        SidebarPanel.TranslationX = 0;
        ContentScrollView.Opacity = 1;
        ContentScrollView.TranslationY = 0;
        PlayerBar.Opacity = 1;
        PlayerBar.TranslationY = 0;
    }

    private async void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not MusicPlayerViewModel viewModel)
            return;

        if (e.PropertyName == nameof(MusicPlayerViewModel.CurrentSection))
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                await AnimateSectionChangeAsync(viewModel);
                UpdateSectionButtons(viewModel.CurrentSection, viewModel.EnableAnimations);
            });
        }

        if (e.PropertyName == nameof(MusicPlayerViewModel.CurrentSongTitle) ||
            e.PropertyName == nameof(MusicPlayerViewModel.EnableAnimations))
        {
            await MainThread.InvokeOnMainThreadAsync(async () => await UpdateNowPlayingAnimationAsync(viewModel));
        }
    }

    private async Task AnimateSectionChangeAsync(MusicPlayerViewModel viewModel)
    {
        if (!viewModel.EnableAnimations)
        {
            SectionTitleLabel.Opacity = 1;
            SectionTitleLabel.TranslationX = 0;
            return;
        }

        await SectionTitleLabel.FadeToAsync(0, 90, Easing.CubicIn);
        SectionTitleLabel.TranslationX = 16;
        await Task.WhenAll(
            SectionTitleLabel.FadeToAsync(1, 180, Easing.CubicOut),
            SectionTitleLabel.TranslateToAsync(0, 0, 180, Easing.CubicOut));
    }

    private void UpdateSectionButtons(string currentSection, bool useAnimations)
    {
        var activeBackground = GetResourceColor("Primary");
        var activeText = Colors.White;
        var idleBackground = GetResourceColor("MutedPanel");
        var idleText = GetResourceColor("OnSurface");

        foreach (var pair in _sectionButtons)
        {
            var isActive = string.Equals(pair.Key, currentSection, StringComparison.OrdinalIgnoreCase);
            var button = pair.Value;
            button.BackgroundColor = isActive ? activeBackground : idleBackground;
            button.TextColor = isActive ? activeText : idleText;

            if (useAnimations)
                _ = button.ScaleToAsync(isActive ? 1.03 : 1, 140, Easing.CubicOut);
            else
                button.Scale = isActive ? 1.03 : 1;
        }
    }

    private async Task UpdateNowPlayingAnimationAsync(MusicPlayerViewModel viewModel)
    {
        _marqueeCancellation?.Cancel();
        _marqueeCancellation?.Dispose();
        _marqueeCancellation = null;

        NowPlayingTitleLabel.AbortAnimation("TranslationX");
        NowPlayingTitleLabel.TranslationX = 0;
        NowPlayingTitleLabel.LineBreakMode = LineBreakMode.TailTruncation;

        if (!viewModel.EnableAnimations ||
            string.IsNullOrWhiteSpace(viewModel.CurrentSongTitle) ||
            viewModel.CurrentSongTitle == "Nothing playing" ||
            NowPlayingTitleHost.Width <= 0)
        {
            return;
        }

        await Task.Delay(60);

        var availableWidth = NowPlayingTitleHost.Width;
        var desiredWidth = NowPlayingTitleLabel.DesiredSize.Width;
        if (desiredWidth <= availableWidth + 6)
            return;

        NowPlayingTitleLabel.LineBreakMode = LineBreakMode.NoWrap;
        var travel = desiredWidth - availableWidth + 24;
        _marqueeCancellation = new CancellationTokenSource();
        var token = _marqueeCancellation.Token;

        _ = RunMarqueeAsync(travel, token);
    }

    private async Task RunMarqueeAsync(double travel, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                NowPlayingTitleLabel.TranslationX = 0;
                await Task.Delay(800, token);
                await NowPlayingTitleLabel.TranslateToAsync(-travel, 0, 5000, Easing.Linear);
                await Task.Delay(500, token);
            }
        }
        catch (TaskCanceledException)
        {
        }
        finally
        {
            NowPlayingTitleLabel.AbortAnimation("TranslationX");
            NowPlayingTitleLabel.TranslationX = 0;
        }
    }

    private Color GetResourceColor(string key)
    {
        return Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
            ? color
            : Colors.Transparent;
    }

    private async void NowPlayingTitleHost_OnSizeChanged(object? sender, EventArgs e)
    {
        if (BindingContext is MusicPlayerViewModel viewModel)
            await UpdateNowPlayingAnimationAsync(viewModel);
    }
}
