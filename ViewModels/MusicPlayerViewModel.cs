using System.Collections.ObjectModel;
using System.Windows.Input;
using MauiApp1.Models;
using MauiApp1.Services;
using Plugin.Maui.Audio;

namespace MauiApp1.ViewModels;

public class MusicPlayerViewModel : BindableObject
{
    private readonly SongLibraryService _libraryService;
    private readonly CommunityService _communityService;
    private readonly AppSessionService _appSessionService;
    private readonly AuthService _authService;
    private readonly IAudioManager _audioManager;

    private readonly List<LocalSong> _allSongs = [];
    private readonly List<FeedPost> _allFeedPosts = [];
    private readonly List<ArtistProfile> _allArtists = [];
    private readonly List<PlaylistSummary> _allPlaylists = [];
    private readonly List<AlbumSummary> _allAlbums = [];
    private readonly List<User> _allUsers = [];

    private IAudioPlayer? _currentPlayer;
    private Stream? _currentAudioStream;
    private IDispatcherTimer? _positionTimer;
    private LocalSong? _currentSong;
    private bool _isPlaying;
    private double _currentPosition;
    private double _totalDuration;
    private bool _isUpdatingPosition;
    private string _currentSection = "Home";
    private string _newPostCaption = string.Empty;
    private string _newPlaylistName = string.Empty;
    private string _newPlaylistDescription = string.Empty;
    private string _databaseSummary = "Loading database...";
    private string _searchText = string.Empty;
    private string _selectedSongFilter = "All songs";
    private bool _useLargeArtwork = Preferences.Get("xtify_large_artwork", false);
    private bool _enableAnimations = Preferences.Get("xtify_enable_animations", true);
    private bool _isBusy;

    public ObservableCollection<LocalSong> Songs { get; } = [];
    public ObservableCollection<LocalSong> LikedSongs { get; } = [];
    public ObservableCollection<FeedPost> FeedPosts { get; } = [];
    public ObservableCollection<ArtistProfile> Artists { get; } = [];
    public ObservableCollection<PlaylistSummary> Playlists { get; } = [];
    public ObservableCollection<AlbumSummary> Albums { get; } = [];
    public ObservableCollection<User> Users { get; } = [];
    public ObservableCollection<string> SongFilters { get; } = ["All songs", "Liked songs", "Recently added", "Uploaded by me"];

    public MusicPlayerViewModel(
        SongLibraryService libraryService,
        CommunityService communityService,
        AppSessionService appSessionService,
        AuthService authService,
        IAudioManager audioManager)
    {
        _libraryService = libraryService;
        _communityService = communityService;
        _appSessionService = appSessionService;
        _authService = authService;
        _audioManager = audioManager;

        PickSongCommand = new Command(async () => await PickSongAsync());
        PlaySongCommand = new Command<LocalSong>(async song => await PlaySongAsync(song));
        PlayCurrentCommand = new Command(PlayCurrent);
        PlayPauseCommand = new Command(PlayPause);
        PauseCommand = new Command(PausePlayback);
        StopCommand = new Command(StopPlayback);
        RemoveSongCommand = new Command<LocalSong>(async song => await RemoveSongAsync(song));
        SkipNextCommand = new Command(async () => await SkipNextAsync());
        SkipPreviousCommand = new Command(async () => await SkipPreviousAsync());
        SeekCommand = new Command<double>(Seek);
        ToggleLikeCommand = new Command<LocalSong>(async song => await ToggleLikeAsync(song));
        PickCoverCommand = new Command<LocalSong>(async song => await PickCoverAsync(song));
        ChangeSectionCommand = new Command<string>(ChangeSection);
        CreatePostCommand = new Command(async () => await CreatePostAsync());
        ToggleFollowArtistCommand = new Command<ArtistProfile>(async artist => await ToggleFollowArtistAsync(artist));
        ChangeProfileImageCommand = new Command(async () => await ChangeProfileImageAsync());
        LogoutCommand = new Command(async () => await LogoutAsync());
        CreatePlaylistCommand = new Command(async () => await CreatePlaylistAsync());
        DeletePlaylistCommand = new Command<PlaylistSummary>(async playlist => await DeletePlaylistAsync(playlist));
        ToggleAlbumLikeCommand = new Command<AlbumSummary>(async album => await ToggleAlbumLikeAsync(album));
        RefreshCommand = new Command(async () => await LoadAllAsync());

        _appSessionService.SessionChanged += async (_, _) =>
        {
            RaiseUserProperties();
            await LoadAllAsync();
        };

        _ = LoadAllAsync();
    }

    public ICommand PickSongCommand { get; }
    public ICommand PlaySongCommand { get; }
    public ICommand PlayCurrentCommand { get; }
    public ICommand PlayPauseCommand { get; }
    public ICommand PauseCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand RemoveSongCommand { get; }
    public ICommand SkipNextCommand { get; }
    public ICommand SkipPreviousCommand { get; }
    public ICommand SeekCommand { get; }
    public ICommand ToggleLikeCommand { get; }
    public ICommand PickCoverCommand { get; }
    public ICommand ChangeSectionCommand { get; }
    public ICommand CreatePostCommand { get; }
    public ICommand ToggleFollowArtistCommand { get; }
    public ICommand ChangeProfileImageCommand { get; }
    public ICommand LogoutCommand { get; }
    public ICommand CreatePlaylistCommand { get; }
    public ICommand DeletePlaylistCommand { get; }
    public ICommand ToggleAlbumLikeCommand { get; }
    public ICommand RefreshCommand { get; }

    public bool IsPlaying
    {
        get => _isPlaying;
        set
        {
            if (_isPlaying == value)
                return;

            _isPlaying = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PlayPauseText));
            OnPropertyChanged(nameof(PlayPauseIcon));
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy == value)
                return;

            _isBusy = value;
            OnPropertyChanged();
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
                return;

            _searchText = value;
            OnPropertyChanged();
            ApplyFilters();
        }
    }

    public string SelectedSongFilter
    {
        get => _selectedSongFilter;
        set
        {
            if (_selectedSongFilter == value)
                return;

            _selectedSongFilter = value;
            OnPropertyChanged();
            ApplyFilters();
        }
    }

    public bool ShowSongFilter => IsHomeSection || IsLibrarySection || IsLikesSection;
    public string SearchPlaceholder => CurrentSection switch
    {
        "Feed" => "Search posts, users, songs",
        "Artists" => "Search artists",
        "Albums" => "Search albums",
        "Playlists" => "Search playlists",
        "Settings" => "Search saved users",
        _ => "Search tracks, artists, albums"
    };

    public string CurrentSongTitle => _currentSong?.Title ?? "Nothing playing";
    public string CurrentSongArtist => _currentSong?.Artist ?? "Local file";
    public string CurrentSongAlbum => _currentSong?.DisplayAlbumTitle ?? "Local Uploads";
    public string CurrentSongCoverPath => _currentSong?.CoverImagePath ?? string.Empty;
    public string CurrentSongPlayCountText => FormatViews(_currentSong?.PlayCount ?? 0);
    public bool HasCurrentSong => _currentSong != null;
    public bool HasSongs => Songs.Count > 0;
    public string PlayPauseText => IsPlaying ? "Pause" : "Play";
    public string PlayPauseIcon => IsPlaying ? "\u23F8" : "\u25B6";
    public string SongsCountText => Songs.Count == 1 ? "1 visible track in XtifyDB" : $"{Songs.Count} visible tracks in XtifyDB";

    public string CurrentSection
    {
        get => _currentSection;
        set
        {
            if (_currentSection == value)
                return;

            _currentSection = value;
            OnPropertyChanged();
            RaiseSectionProperties();
            ApplyFilters();
        }
    }

    public bool IsHomeSection => CurrentSection == "Home";
    public bool IsFeedSection => CurrentSection == "Feed";
    public bool IsLibrarySection => CurrentSection == "Library";
    public bool IsLikesSection => CurrentSection == "Likes";
    public bool IsPlaylistsSection => CurrentSection == "Playlists";
    public bool IsAlbumsSection => CurrentSection == "Albums";
    public bool IsArtistsSection => CurrentSection == "Artists";
    public bool IsSettingsSection => CurrentSection == "Settings";

    public bool IsDarkTheme
    {
        get => _appSessionService.CurrentTheme == AppTheme.Dark;
        set
        {
            _appSessionService.SetTheme(value ? AppTheme.Dark : AppTheme.Light);
            OnPropertyChanged();
        }
    }

    public bool UseLargeArtwork
    {
        get => _useLargeArtwork;
        set
        {
            if (_useLargeArtwork == value)
                return;

            _useLargeArtwork = value;
            Preferences.Set("xtify_large_artwork", value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(PlayerArtworkSize));
        }
    }

    public bool EnableAnimations
    {
        get => _enableAnimations;
        set
        {
            if (_enableAnimations == value)
                return;

            _enableAnimations = value;
            Preferences.Set("xtify_enable_animations", value);
            OnPropertyChanged();
        }
    }

    public double PlayerArtworkSize => UseLargeArtwork ? 84 : 56;

    public string NewPostCaption
    {
        get => _newPostCaption;
        set
        {
            if (_newPostCaption == value)
                return;

            _newPostCaption = value;
            OnPropertyChanged();
        }
    }

    public string NewPlaylistName
    {
        get => _newPlaylistName;
        set
        {
            if (_newPlaylistName == value)
                return;

            _newPlaylistName = value;
            OnPropertyChanged();
        }
    }

    public string NewPlaylistDescription
    {
        get => _newPlaylistDescription;
        set
        {
            if (_newPlaylistDescription == value)
                return;

            _newPlaylistDescription = value;
            OnPropertyChanged();
        }
    }

    public string DatabaseSummary
    {
        get => _databaseSummary;
        set
        {
            if (_databaseSummary == value)
                return;

            _databaseSummary = value;
            OnPropertyChanged();
        }
    }

    public string DatabaseConnectionLabel => @"CRAZYDIGAH / XtifyDB";
    public string CurrentUserName => _appSessionService.CurrentUser?.FullName ?? "Guest Listener";
    public string CurrentUserHandle => $"@{_appSessionService.CurrentUser?.Username ?? "guest"}";
    public string CurrentUserAvatarPath => _appSessionService.CurrentUser?.AvatarUrl ?? string.Empty;
    public string CurrentUserInitials => BuildInitials(CurrentUserName);
    public bool IsArtistAccount => _appSessionService.CurrentUser?.IsArtist == true;
    public string CurrentUserBadge => _appSessionService.CurrentUser?.IsVerifiedArtist == true ? "\u2713" : string.Empty;

    public double CurrentPosition
    {
        get => _currentPosition;
        set
        {
            if (Math.Abs(_currentPosition - value) < 0.01)
                return;

            _currentPosition = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentPositionText));
            if (!_isUpdatingPosition && _currentPlayer != null)
                Seek(value);
        }
    }

    public string CurrentPositionText => FormatTime(CurrentPosition);

    public double TotalDuration
    {
        get => _totalDuration;
        set
        {
            if (Math.Abs(_totalDuration - value) < 0.01)
                return;

            _totalDuration = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TotalDurationText));
        }
    }

    public string TotalDurationText => FormatTime(TotalDuration);

    private int? CurrentUserId => _appSessionService.CurrentUser is { Id: > 0 } user ? user.Id : null;

    private async Task LoadAllAsync()
    {
        if (IsBusy)
            return;

        try
        {
            IsBusy = true;
            await LoadSongsAsync();
            await LoadFeedAsync();
            await LoadArtistsAsync();
            await LoadPlaylistsAsync();
            await LoadAlbumsAsync();
            await LoadUsersAsync();
            await LoadStatsAsync();
        }
        catch (Exception ex)
        {
            await ShowAlert("Load failed", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadSongsAsync()
    {
        _allSongs.Clear();
        _allSongs.AddRange(await _libraryService.GetAllSongsAsync(CurrentUserId));
        ApplySongFilter();
    }

    private async Task LoadFeedAsync()
    {
        _allFeedPosts.Clear();
        _allFeedPosts.AddRange(await _communityService.GetFeedPostsAsync());
        ApplyFeedFilter();
    }

    private async Task LoadArtistsAsync()
    {
        _allArtists.Clear();
        _allArtists.AddRange(await _communityService.GetArtistsAsync(CurrentUserId));
        ApplyArtistFilter();
    }

    private async Task LoadPlaylistsAsync()
    {
        _allPlaylists.Clear();
        _allPlaylists.AddRange(await _communityService.GetPlaylistsAsync(CurrentUserId));
        ApplyPlaylistFilter();
    }

    private async Task LoadAlbumsAsync()
    {
        _allAlbums.Clear();
        _allAlbums.AddRange(await _communityService.GetAlbumsAsync(CurrentUserId));
        ApplyAlbumFilter();
    }

    private async Task LoadUsersAsync()
    {
        _allUsers.Clear();
        _allUsers.AddRange(await _communityService.GetUsersAsync());
        ApplyUserFilter();
    }

    private async Task LoadStatsAsync()
    {
        var stats = await _communityService.GetDatabaseStatsAsync();
        DatabaseSummary = string.Join("  |  ", stats.Select(item => $"{item.Key}: {item.Value}"));
    }

    private void ApplyFilters()
    {
        ApplySongFilter();
        ApplyFeedFilter();
        ApplyArtistFilter();
        ApplyPlaylistFilter();
        ApplyAlbumFilter();
        ApplyUserFilter();
    }

    private void ApplySongFilter()
    {
        IEnumerable<LocalSong> filtered = _allSongs;
        var search = SearchText.Trim();

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(song =>
                song.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                song.Artist.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                song.DisplayAlbumTitle.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        filtered = SelectedSongFilter switch
        {
            "Liked songs" => filtered.Where(song => song.IsLiked),
            "Recently added" => filtered.OrderByDescending(song => song.AddedAt).Take(15),
            "Uploaded by me" when _appSessionService.CurrentUser != null =>
                filtered.Where(song => string.Equals(song.Artist, _appSessionService.CurrentUser.FullName, StringComparison.OrdinalIgnoreCase)),
            _ => filtered.OrderByDescending(song => song.AddedAt)
        };

        ReplaceCollection(Songs, filtered);
        ReplaceCollection(LikedSongs, _allSongs.Where(song =>
            song.IsLiked &&
            (string.IsNullOrWhiteSpace(search) ||
             song.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
             song.Artist.Contains(search, StringComparison.OrdinalIgnoreCase))));

        OnPropertyChanged(nameof(SongsCountText));
        OnPropertyChanged(nameof(HasSongs));
    }

    private void ApplyFeedFilter()
    {
        IEnumerable<FeedPost> filtered = _allFeedPosts.OrderByDescending(post => post.CreatedAt);
        var search = SearchText.Trim();

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(post =>
                post.Caption.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                post.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                post.UserName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                post.SongTitle.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                post.ArtistName.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        ReplaceCollection(FeedPosts, filtered);
    }

    private void ApplyArtistFilter()
    {
        IEnumerable<ArtistProfile> filtered = _allArtists.OrderByDescending(artist => artist.Followers);
        var search = SearchText.Trim();

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(artist =>
                artist.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                artist.UserName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                artist.Genre.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        ReplaceCollection(Artists, filtered);
    }

    private void ApplyPlaylistFilter()
    {
        IEnumerable<PlaylistSummary> filtered = _allPlaylists.OrderByDescending(playlist => playlist.DatabaseId);
        var search = SearchText.Trim();

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(playlist =>
                playlist.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                playlist.OwnerName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                playlist.Description.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        ReplaceCollection(Playlists, filtered);
    }

    private void ApplyAlbumFilter()
    {
        IEnumerable<AlbumSummary> filtered = _allAlbums.OrderByDescending(album => album.ReleaseYear);
        var search = SearchText.Trim();

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(album =>
                album.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                album.ArtistName.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        ReplaceCollection(Albums, filtered);
    }

    private void ApplyUserFilter()
    {
        IEnumerable<User> filtered = _allUsers.OrderByDescending(user => user.CreatedAt);
        var search = SearchText.Trim();

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(user =>
                user.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                user.Username.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                user.Email.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        ReplaceCollection(Users, filtered);
    }

    private async Task PickSongAsync()
    {
        try
        {
            var result = await FilePicker.PickAsync(new PickOptions
            {
                PickerTitle = "Select a music file",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    { DevicePlatform.WinUI, [".mp3", ".wav", ".m4a"] },
                    { DevicePlatform.Android, ["audio/mpeg", "audio/wav", "audio/mp4"] },
                    { DevicePlatform.iOS, ["public.mp3", "com.microsoft.waveform-audio", "public.mpeg-4-audio"] }
                })
            });

            if (result == null)
                return;

            if (!string.IsNullOrWhiteSpace(result.FullPath) && File.Exists(result.FullPath))
                await _libraryService.AddSongAsync(result.FullPath, _appSessionService.CurrentUser);
            else
                await _libraryService.AddSongAsync(result, _appSessionService.CurrentUser);

            await LoadSongsAsync();
            await LoadAlbumsAsync();
            await LoadStatsAsync();
            ChangeSection("Library");
        }
        catch (Exception ex)
        {
            await ShowAlert("Upload failed", ex.Message);
        }
    }

    private async Task PlaySongAsync(LocalSong? song)
    {
        if (song == null)
            return;

        StopPlayback();

        if (!File.Exists(song.FilePath))
        {
            await ShowAlert("Track missing", "The audio file could not be found on this device.");
            return;
        }

        try
        {
            _currentSong = song;
            RaiseCurrentSongProperties();

            _currentAudioStream = File.OpenRead(song.FilePath);
            _currentPlayer = _audioManager.CreatePlayer(_currentAudioStream);
            _currentPlayer.PlaybackEnded += OnPlaybackEnded;

            var playerDuration = Math.Max(0, _currentPlayer.Duration);
            TotalDuration = song.DurationSeconds > 0 ? song.DurationSeconds : playerDuration;

            if (song.DurationSeconds <= 0 && playerDuration > 0)
            {
                song.DurationSeconds = playerDuration;
                await _libraryService.UpdateSongAsync(song);
                TotalDuration = playerDuration;
            }

            CurrentPosition = 0;
            await _libraryService.IncrementPlayCountAsync(song.DatabaseId, CurrentUserId);
            song.PlayCount++;
            OnPropertyChanged(nameof(CurrentSongPlayCountText));

            _currentPlayer.Play();
            IsPlaying = true;
            StartPositionTimer();
        }
        catch (Exception ex)
        {
            await ShowAlert("Playback failed", ex.Message);
        }
    }

    private void PlayCurrent()
    {
        if (_currentPlayer == null)
            return;

        _currentPlayer.Play();
        IsPlaying = true;
        StartPositionTimer();
    }

    private void PlayPause()
    {
        if (_currentPlayer == null && _currentSong != null)
        {
            _ = PlaySongAsync(_currentSong);
            return;
        }

        if (IsPlaying)
            PausePlayback();
        else
            PlayCurrent();
    }

    private void PausePlayback()
    {
        _currentPlayer?.Pause();
        IsPlaying = false;
        StopPositionTimer();
    }

    private async Task SkipNextAsync()
    {
        if (Songs.Count == 0)
            return;

        var currentIndex = _currentSong == null ? -1 : Songs.IndexOf(_currentSong);
        var nextIndex = (currentIndex + 1) % Songs.Count;
        await PlaySongAsync(Songs[nextIndex]);
    }

    private async Task SkipPreviousAsync()
    {
        if (Songs.Count == 0)
            return;

        var currentIndex = _currentSong == null ? 0 : Songs.IndexOf(_currentSong);
        var previousIndex = (currentIndex - 1 + Songs.Count) % Songs.Count;
        await PlaySongAsync(Songs[previousIndex]);
    }

    private void Seek(double seconds)
    {
        if (_currentPlayer == null || seconds < 0)
            return;

        _currentPlayer.Seek(Math.Min(seconds, Math.Max(TotalDuration, 0)));
        UpdatePosition();
    }

    private void StopPlayback()
    {
        if (_currentPlayer != null)
        {
            _currentPlayer.PlaybackEnded -= OnPlaybackEnded;
            _currentPlayer.Stop();
            _currentPlayer.Dispose();
            _currentPlayer = null;
        }

        _currentAudioStream?.Dispose();
        _currentAudioStream = null;
        StopPositionTimer();
        IsPlaying = false;
        CurrentPosition = 0;
    }

    private void UpdatePosition()
    {
        if (_currentPlayer == null)
            return;

        try
        {
            _isUpdatingPosition = true;
            CurrentPosition = _currentPlayer.CurrentPosition;
            if (TotalDuration <= 0 && _currentSong?.DurationSeconds > 0)
                TotalDuration = _currentSong.DurationSeconds;
        }
        finally
        {
            _isUpdatingPosition = false;
        }
    }

    private void StartPositionTimer()
    {
        _positionTimer ??= Application.Current?.Dispatcher.CreateTimer();
        if (_positionTimer == null)
            return;

        _positionTimer.Interval = TimeSpan.FromMilliseconds(500);
        _positionTimer.Tick -= OnPositionTimerTick;
        _positionTimer.Tick += OnPositionTimerTick;
        _positionTimer.Start();
    }

    private void StopPositionTimer()
    {
        if (_positionTimer == null)
            return;

        _positionTimer.Stop();
        _positionTimer.Tick -= OnPositionTimerTick;
    }

    private void OnPositionTimerTick(object? sender, EventArgs e)
    {
        UpdatePosition();
    }

    private void OnPlaybackEnded(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(async () => await SkipNextAsync());
    }

    private async Task RemoveSongAsync(LocalSong? song)
    {
        if (song == null)
            return;

        try
        {
            if (_currentSong?.DatabaseId == song.DatabaseId)
                StopPlayback();

            await _libraryService.RemoveSongAsync(song);

            if (_currentSong?.DatabaseId == song.DatabaseId)
            {
                _currentSong = null;
                RaiseCurrentSongProperties();
            }

            await LoadSongsAsync();
            await LoadAlbumsAsync();
            await LoadFeedAsync();
            await LoadStatsAsync();
        }
        catch (Exception ex)
        {
            await ShowAlert("Delete failed", ex.Message);
        }
    }

    private async Task ToggleLikeAsync(LocalSong? song)
    {
        if (song == null)
            return;

        if (CurrentUserId is not > 0)
        {
            await ShowAlert("Login required", "Please sign in to save likes.");
            return;
        }

        try
        {
            await _libraryService.ToggleLikeAsync(song.DatabaseId, CurrentUserId.Value);
            await LoadSongsAsync();
            await LoadAlbumsAsync();
            await LoadStatsAsync();
        }
        catch (Exception ex)
        {
            await ShowAlert("Like failed", ex.Message);
        }
    }

    private async Task PickCoverAsync(LocalSong? song)
    {
        if (song == null)
            return;

        try
        {
            var result = await FilePicker.PickAsync(new PickOptions
            {
                PickerTitle = "Choose cover image",
                FileTypes = FilePickerFileType.Images
            });

            if (result == null)
                return;

            song.CoverImagePath = await _libraryService.SaveCoverImageAsync(song, result);
            await _libraryService.UpdateSongAsync(song);
            await LoadSongsAsync();
            await LoadAlbumsAsync();
            RaiseCurrentSongProperties();
        }
        catch (Exception ex)
        {
            await ShowAlert("Cover upload failed", ex.Message);
        }
    }

    private void ChangeSection(string? section)
    {
        if (!string.IsNullOrWhiteSpace(section))
            CurrentSection = section;
    }

    private async Task CreatePostAsync()
    {
        if (_appSessionService.CurrentUser == null || CurrentUserId is not > 0)
        {
            await ShowAlert("Post unavailable", "Sign in first so Xtify can save your post.");
            return;
        }

        var message = NewPostCaption.Trim();
        if (_currentSong == null && string.IsNullOrWhiteSpace(message))
        {
            await ShowAlert("Post unavailable", "Write something or start a song before posting.");
            return;
        }

        if (message.Length > 500)
        {
            await ShowAlert("Post too long", "Postarea trebuie sa aiba cel mult 500 de caractere.");
            return;
        }

        try
        {
            await _communityService.AddPostAsync(_appSessionService.CurrentUser, _currentSong, message);
            NewPostCaption = string.Empty;
            await LoadFeedAsync();
            await LoadStatsAsync();
        }
        catch (Exception ex)
        {
            await ShowAlert("Post failed", ex.Message);
        }
    }

    private async Task ToggleFollowArtistAsync(ArtistProfile? artist)
    {
        if (artist == null)
            return;

        if (CurrentUserId is not > 0)
        {
            await ShowAlert("Login required", "Please sign in to follow artists.");
            return;
        }

        try
        {
            await _communityService.ToggleFollowArtistAsync(CurrentUserId.Value, artist.DatabaseId);
            await LoadArtistsAsync();
            await LoadStatsAsync();
        }
        catch (Exception ex)
        {
            await ShowAlert("Follow failed", ex.Message);
        }
    }

    private async Task ToggleAlbumLikeAsync(AlbumSummary? album)
    {
        if (album == null)
            return;

        if (CurrentUserId is not > 0)
        {
            await ShowAlert("Login required", "Please sign in to like albums.");
            return;
        }

        try
        {
            await _communityService.ToggleAlbumLikeAsync(CurrentUserId.Value, album.DatabaseId);
            await LoadAlbumsAsync();
            await LoadStatsAsync();
        }
        catch (Exception ex)
        {
            await ShowAlert("Album like failed", ex.Message);
        }
    }

    private async Task CreatePlaylistAsync()
    {
        if (CurrentUserId is not > 0)
        {
            await ShowAlert("Login required", "Please sign in to create playlists.");
            return;
        }

        var name = NewPlaylistName.Trim();
        var description = NewPlaylistDescription.Trim();

        if (name.Length < 3)
        {
            await ShowAlert("Playlist name needed", "Dati playlist-ului un nume de cel putin 3 caractere.");
            return;
        }

        if (description.Length > 250)
        {
            await ShowAlert("Description too long", "Descrierea playlist-ului trebuie sa aiba cel mult 250 de caractere.");
            return;
        }

        try
        {
            await _communityService.CreatePlaylistAsync(CurrentUserId.Value, name, description, _currentSong?.DatabaseId);
            NewPlaylistName = string.Empty;
            NewPlaylistDescription = string.Empty;
            await LoadPlaylistsAsync();
            await LoadStatsAsync();
        }
        catch (Exception ex)
        {
            await ShowAlert("Playlist failed", ex.Message);
        }
    }

    private async Task DeletePlaylistAsync(PlaylistSummary? playlist)
    {
        if (playlist == null || CurrentUserId is not > 0)
            return;

        try
        {
            await _communityService.DeletePlaylistAsync(playlist.DatabaseId, CurrentUserId.Value);
            await LoadPlaylistsAsync();
            await LoadStatsAsync();
        }
        catch (Exception ex)
        {
            await ShowAlert("Delete playlist failed", ex.Message);
        }
    }

    private async Task ChangeProfileImageAsync()
    {
        if (_appSessionService.CurrentUser == null || CurrentUserId is not > 0)
            return;

        try
        {
            var result = await FilePicker.PickAsync(new PickOptions
            {
                PickerTitle = "Choose profile image",
                FileTypes = FilePickerFileType.Images
            });

            if (result == null)
                return;

            var extension = Path.GetExtension(result.FileName);
            var profilePath = Path.Combine(FileSystem.AppDataDirectory, $"profile_{_appSessionService.CurrentUser.Username}{extension}");

            await using var source = await result.OpenReadAsync();
            await using var destination = File.Create(profilePath);
            await source.CopyToAsync(destination);

            var user = _appSessionService.CurrentUser;
            user.AvatarUrl = profilePath;
            await _authService.UpdateProfileAsync(user);
            _appSessionService.UpdateProfile(user);
            RaiseUserProperties();
            await LoadUsersAsync();
        }
        catch (Exception ex)
        {
            await ShowAlert("Profile image failed", ex.Message);
        }
    }

    private async Task LogoutAsync()
    {
        StopPlayback();
        _appSessionService.Logout();
        await Shell.Current.GoToAsync("//login");
    }

    private void RaiseCurrentSongProperties()
    {
        OnPropertyChanged(nameof(CurrentSongTitle));
        OnPropertyChanged(nameof(CurrentSongArtist));
        OnPropertyChanged(nameof(CurrentSongAlbum));
        OnPropertyChanged(nameof(CurrentSongCoverPath));
        OnPropertyChanged(nameof(CurrentSongPlayCountText));
        OnPropertyChanged(nameof(HasCurrentSong));
    }

    private void RaiseUserProperties()
    {
        OnPropertyChanged(nameof(CurrentUserName));
        OnPropertyChanged(nameof(CurrentUserHandle));
        OnPropertyChanged(nameof(CurrentUserAvatarPath));
        OnPropertyChanged(nameof(CurrentUserInitials));
        OnPropertyChanged(nameof(IsArtistAccount));
        OnPropertyChanged(nameof(CurrentUserBadge));
    }

    private void RaiseSectionProperties()
    {
        OnPropertyChanged(nameof(IsHomeSection));
        OnPropertyChanged(nameof(IsFeedSection));
        OnPropertyChanged(nameof(IsLibrarySection));
        OnPropertyChanged(nameof(IsLikesSection));
        OnPropertyChanged(nameof(IsPlaylistsSection));
        OnPropertyChanged(nameof(IsAlbumsSection));
        OnPropertyChanged(nameof(IsArtistsSection));
        OnPropertyChanged(nameof(IsSettingsSection));
        OnPropertyChanged(nameof(ShowSongFilter));
        OnPropertyChanged(nameof(SearchPlaceholder));
    }

    private static string FormatTime(double seconds)
    {
        if (seconds <= 0)
            return "00:00";

        var span = TimeSpan.FromSeconds(seconds);
        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours:D2}:{span.Minutes:D2}:{span.Seconds:D2}"
            : $"{span.Minutes:D2}:{span.Seconds:D2}";
    }

    public static string FormatViews(int value)
    {
        return value switch
        {
            >= 1_000_000 => $"{value / 1_000_000d:0.#}M",
            >= 1_000 => $"{value / 1_000d:0.#}K",
            _ => value.ToString()
        };
    }

    public static string BuildInitials(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "XT";

        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "XT",
            1 => parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant(),
            _ => $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}"
        };
    }

    private static void ReplaceCollection<T>(ObservableCollection<T> target, IEnumerable<T> values)
    {
        target.Clear();
        foreach (var value in values)
            target.Add(value);
    }

    private async Task ShowAlert(string title, string message)
    {
        var window = Application.Current?.Windows?.FirstOrDefault();
        if (window?.Page != null)
            await window.Page.DisplayAlertAsync(title, message, "OK");
    }
}
