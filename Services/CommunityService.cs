using MauiApp1.Models;

namespace MauiApp1.Services;

public class CommunityService
{
    private readonly XtifyDataService _dataService;

    public CommunityService(XtifyDataService dataService)
    {
        _dataService = dataService;
    }

    public Task<List<FeedPost>> GetFeedPostsAsync() => _dataService.GetFeedPostsAsync();

    public Task<List<ArtistProfile>> GetArtistsAsync(int? currentUserId) => _dataService.GetArtistsAsync(currentUserId);

    public Task<List<PlaylistSummary>> GetPlaylistsAsync(int? currentUserId) => _dataService.GetPlaylistsAsync(currentUserId);

    public Task<List<AlbumSummary>> GetAlbumsAsync(int? currentUserId) => _dataService.GetAlbumsAsync(currentUserId);

    public Task<List<User>> GetUsersAsync() => _dataService.GetUsersAsync();

    public Task<Dictionary<string, int>> GetDatabaseStatsAsync() => _dataService.GetDatabaseStatsAsync();

    public Task ToggleFollowArtistAsync(int userId, int artistId) => _dataService.ToggleFollowArtistAsync(userId, artistId);

    public Task ToggleAlbumLikeAsync(int userId, int albumId) => _dataService.ToggleAlbumLikeAsync(albumId, userId);

    public Task AddPostAsync(User user, LocalSong? song, string caption)
    {
        var message = string.IsNullOrWhiteSpace(caption)
            ? song == null ? "Posted from Xtify." : $"Now playing {song.Title}"
            : caption.Trim();
        return _dataService.AddPostAsync(user.Id, song?.DatabaseId, message);
    }

    public Task<int> CreatePlaylistAsync(int userId, string name, string description, int? firstSongId)
        => _dataService.CreatePlaylistAsync(userId, name, description, firstSongId);

    public Task DeletePlaylistAsync(int playlistId, int userId) => _dataService.DeletePlaylistAsync(playlistId, userId);
}
