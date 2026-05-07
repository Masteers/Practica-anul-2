using System.Collections.ObjectModel;
using System.Windows.Input;
using Plugin.Maui.Audio;
using MauiApp1.Models;
using MauiApp1.Services;

namespace MauiApp1.ViewModels;

public class MusicPlayerViewModel : BindableObject
{
    private readonly SongLibraryService _library;
    private readonly IAudioManager _audioManager;
    private IAudioPlayer? _player;
    private LocalSong? _currentSong;
    private bool _isPlaying;

    public ObservableCollection<LocalSong> Songs { get; } = new();
    public bool IsPlaying { get => _isPlaying; set { _isPlaying = value; OnPropertyChanged(); } }

    public ICommand PickSongCommand { get; }
    public ICommand PlaySongCommand { get; }
    public ICommand PauseCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand RemoveSongCommand { get; }

    public MusicPlayerViewModel(SongLibraryService library, IAudioManager audioManager)
    {
        _library = library;
        _audioManager = audioManager;
        PickSongCommand = new Command(async () => await PickSong());
        PlaySongCommand = new Command<LocalSong>(async (s) => await PlaySong(s));
        PauseCommand = new Command(() => _player?.Pause());
        StopCommand = new Command(Stop);
        RemoveSongCommand = new Command<LocalSong>(RemoveSong);
        Refresh();
    }

    private void Refresh()
    {
        Songs.Clear();
        foreach (var s in _library.GetAllSongs())
            Songs.Add(s);
    }

    private async Task PickSong()
    {
        var result = await FilePicker.PickAsync(new PickOptions
        {
            PickerTitle = "Selectați fișier MP3",
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.WinUI, new[] { ".mp3" } },
                { DevicePlatform.Android, new[] { "audio/mpeg" } },
                { DevicePlatform.iOS, new[] { "public.mp3" } }
            })
        });
        if (result != null)
        {
            await _library.AddSongAsync(result.FullPath);
            Refresh();
        }
    }

    private async Task PlaySong(LocalSong song)
    {
        Stop();
        if (!File.Exists(song.FilePath))
        {
            await Application.Current.MainPage.DisplayAlert("Eroare", "Fișierul nu există.", "OK");
            return;
        }
        _currentSong = song;
        _player = _audioManager.CreatePlayer(song.FilePath);
        _player.Play();
        IsPlaying = true;
    }

    private void Stop()
    {
        _player?.Stop();
        _player?.Dispose();
        _player = null;
        IsPlaying = false;
    }

    private void RemoveSong(LocalSong song)
    {
        _library.RemoveSong(song.Id);
        Refresh();
        if (_currentSong?.Id == song.Id)
            Stop();
    }
}