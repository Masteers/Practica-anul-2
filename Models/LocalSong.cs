namespace MauiApp1.Models;

public class LocalSong
{
    public int DatabaseId { get; set; }
    public int ArtistId { get; set; }
    public int? AlbumId { get; set; }
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = "Unknown Artist";
    public string AlbumTitle { get; set; } = "Single";
    public string FilePath { get; set; } = string.Empty;
    public string CoverImagePath { get; set; } = string.Empty;
    public double DurationSeconds { get; set; }
    public int PlayCount { get; set; }
    public bool IsLiked { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.Now;

    public string FormattedDuration
    {
        get
        {
            if (DurationSeconds <= 0)
                return "00:00";

            var span = TimeSpan.FromSeconds(DurationSeconds);
            return span.TotalHours >= 1
                ? $"{(int)span.TotalHours:D2}:{span.Minutes:D2}:{span.Seconds:D2}"
                : $"{span.Minutes:D2}:{span.Seconds:D2}";
        }
    }

    public string FormattedPlayCount => PlayCount switch
    {
        >= 1_000_000 => $"{PlayCount / 1_000_000d:0.#}M plays",
        >= 1_000 => $"{PlayCount / 1_000d:0.#}K plays",
        _ => $"{PlayCount} plays"
    };

    public string DisplayAlbumTitle => string.IsNullOrWhiteSpace(AlbumTitle) ? "Single" : AlbumTitle;
}
