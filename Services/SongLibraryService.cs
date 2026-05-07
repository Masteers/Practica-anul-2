using System.Text.Json;
using MauiApp1.Models;

namespace MauiApp1.Services;

public class SongLibraryService
{
    private readonly string _songsFilePath;
    private List<LocalSong> _songs = new();

    public SongLibraryService()
    {
        var appData = FileSystem.AppDataDirectory;
        _songsFilePath = Path.Combine(appData, "songs.json");
        LoadSongs();
    }

    private void LoadSongs()
    {
        if (File.Exists(_songsFilePath))
        {
            var json = File.ReadAllText(_songsFilePath);
            _songs = JsonSerializer.Deserialize<List<LocalSong>>(json) ?? new List<LocalSong>();
        }
    }

    private void SaveSongs()
    {
        var json = JsonSerializer.Serialize(_songs);
        File.WriteAllText(_songsFilePath, json);
    }

    public List<LocalSong> GetAllSongs() => _songs.ToList();

    public async Task AddSongAsync(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        var destPath = Path.Combine(FileSystem.AppDataDirectory, fileName);
        if (!File.Exists(destPath))
            File.Copy(filePath, destPath);

        var song = new LocalSong
        {
            Title = Path.GetFileNameWithoutExtension(fileName),
            FilePath = destPath
        };
        _songs.Add(song);
        SaveSongs();
    }

    public void RemoveSong(string id)
    {
        var song = _songs.FirstOrDefault(s => s.Id == id);
        if (song != null)
        {
            if (File.Exists(song.FilePath))
                File.Delete(song.FilePath);
            _songs.Remove(song);
            SaveSongs();
        }
    }
}