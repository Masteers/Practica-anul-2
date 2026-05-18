using MauiApp1.Models;
using Plugin.Maui.Audio;
using TagLib;
using IOFile = System.IO.File;

namespace MauiApp1.Services;

public class SongLibraryService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3",
        ".wav",
        ".m4a"
    };

    private readonly IAudioManager _audioManager;
    private readonly XtifyDataService _dataService;

    public SongLibraryService(IAudioManager audioManager, XtifyDataService dataService)
    {
        _audioManager = audioManager;
        _dataService = dataService;
    }

    public Task<List<LocalSong>> GetAllSongsAsync(int? currentUserId) => _dataService.GetSongsAsync(currentUserId);

    public async Task<LocalSong> AddSongAsync(FileResult file, User? currentUser)
    {
        ValidateAudioExtension(file.FileName);

        var fileName = Path.GetFileName(file.FileName);
        var destinationPath = GetAvailableSongPath(fileName);

        await using var source = await file.OpenReadAsync();
        await using var destination = IOFile.Create(destinationPath);
        await source.CopyToAsync(destination);

        return await AddSongFromPathAsync(destinationPath, currentUser);
    }

    public async Task<LocalSong> AddSongAsync(string filePath, User? currentUser)
    {
        ValidateAudioExtension(filePath);

        var fileName = Path.GetFileName(filePath);
        var destinationPath = GetAvailableSongPath(fileName);

        if (!Path.GetFullPath(filePath).Equals(Path.GetFullPath(destinationPath), StringComparison.OrdinalIgnoreCase))
            IOFile.Copy(filePath, destinationPath);

        return await AddSongFromPathAsync(destinationPath, currentUser);
    }

    public Task UpdateSongAsync(LocalSong song) => _dataService.UpdateSongAsync(song);

    public Task IncrementPlayCountAsync(int songId, int? userId) => _dataService.IncrementPlayCountAsync(songId, userId);

    public Task ToggleLikeAsync(int songId, int userId) => _dataService.ToggleSongLikeAsync(songId, userId);

    public async Task<string> SaveCoverImageAsync(LocalSong song, FileResult file)
    {
        var extension = Path.GetExtension(file.FileName);
        var coverPath = Path.Combine(FileSystem.AppDataDirectory, $"cover_{song.DatabaseId}_{DateTime.Now.Ticks}{extension}");

        await using var source = await file.OpenReadAsync();
        await using var destination = IOFile.Create(coverPath);
        await source.CopyToAsync(destination);

        song.CoverImagePath = coverPath;
        await _dataService.UpdateSongAsync(song);
        return coverPath;
    }

    public async Task RemoveSongAsync(LocalSong song)
    {
        await _dataService.DeleteSongAsync(song.DatabaseId);

        TryDeleteFile(song.FilePath);
        TryDeleteFile(song.CoverImagePath);
    }

    private async Task<LocalSong> AddSongFromPathAsync(string path, User? currentUser)
    {
        var fileName = Path.GetFileName(path);
        var (artist, title) = ParseTrackInfo(fileName);
        var song = new LocalSong
        {
            Title = title,
            Artist = currentUser?.IsArtist == true ? currentUser.FullName : artist,
            AlbumTitle = currentUser?.IsArtist == true ? $"{currentUser.FullName} Singles" : "Local Uploads",
            FilePath = path,
            DurationSeconds = ReadDuration(path),
            CoverImagePath = string.Empty,
            PlayCount = 0,
            AddedAt = DateTime.Now
        };

        song.DatabaseId = await _dataService.AddSongAsync(song, currentUser?.Id);
        song.Id = song.DatabaseId.ToString();
        return song;
    }

    private static (string Artist, string Title) ParseTrackInfo(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName)
            .Replace("_-_", " - ", StringComparison.Ordinal)
            .Replace('_', ' ');

        var parts = name.Split(" - ", 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2)
            return (parts[0], parts[1]);

        return ("Unknown Artist", name);
    }

    private double ReadDuration(string filePath)
    {
        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            var duration = tagFile.Properties.Duration.TotalSeconds;
            if (duration > 0)
                return duration;
        }
        catch
        {
        }

        try
        {
            using var stream = IOFile.OpenRead(filePath);
            using var player = _audioManager.CreatePlayer(stream);
            return Math.Max(0, player.Duration);
        }
        catch
        {
            return 0;
        }
    }

    private static string GetAvailableSongPath(string fileName)
    {
        var baseName = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        var destinationPath = Path.Combine(FileSystem.AppDataDirectory, fileName);
        var copyNumber = 1;

        while (IOFile.Exists(destinationPath))
        {
            destinationPath = Path.Combine(FileSystem.AppDataDirectory, $"{baseName} ({copyNumber}){extension}");
            copyNumber++;
        }

        return destinationPath;
    }

    private static void ValidateAudioExtension(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
            throw new InvalidOperationException("Xtify accepta doar fisiere MP3, WAV sau M4A.");
    }

    private static void TryDeleteFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !IOFile.Exists(path))
            return;

        try
        {
            IOFile.Delete(path);
        }
        catch
        {
        }
    }
}
