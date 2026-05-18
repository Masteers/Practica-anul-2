using MauiApp1.ViewModels;

namespace MauiApp1.Controls;

public partial class MusicPlayerControl : Grid
{
    public MusicPlayerControl()
    {
        InitializeComponent();
        BindingContext = App.Current?.Handler?.MauiContext?.Services?.GetService<MusicPlayerViewModel>();
    }
}