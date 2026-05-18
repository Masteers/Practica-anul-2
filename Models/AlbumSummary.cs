namespace MauiApp1.Models;

public class AlbumSummary
{
    public int DatabaseId { get; set; }
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = string.Empty;
    public string ArtistName { get; set; } = string.Empty;
    public string AccentHex { get; set; } = "#2563EB";
    public string CoverImagePath { get; set; } = string.Empty;
    public int ReleaseYear { get; set; }
    public int TrackCount { get; set; }
    public int LikeCount { get; set; }
    public bool IsLiked { get; set; }

    public string FormattedLikeCount => LikeCount switch
    {
        >= 1_000_000 => $"{LikeCount / 1_000_000d:0.#}M likes",
        >= 1_000 => $"{LikeCount / 1_000d:0.#}K likes",
        _ => $"{LikeCount} likes"
    };

    public string LikeButtonText => IsLiked ? "Liked" : "Like album";
}
