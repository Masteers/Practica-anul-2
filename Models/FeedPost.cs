namespace MauiApp1.Models;

public class FeedPost
{
    public int DatabaseId { get; set; }
    public int SongId { get; set; }
    public int UserId { get; set; }
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AccentHex { get; set; } = "#2563EB";
    public string AvatarPath { get; set; } = string.Empty;
    public bool IsVerifiedArtist { get; set; }
    public string Caption { get; set; } = string.Empty;
    public string SongTitle { get; set; } = string.Empty;
    public string ArtistName { get; set; } = string.Empty;
    public string CoverImagePath { get; set; } = string.Empty;
    public double DurationSeconds { get; set; }
    public int LikeCount { get; set; }
    public int CommentCount { get; set; }
    public int ViewCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public string Initials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(DisplayName))
                return "XT";

            var parts = DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length switch
            {
                0 => "XT",
                1 => parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant(),
                _ => $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}"
            };
        }
    }

    public string FormattedDuration
    {
        get
        {
            if (DurationSeconds <= 0)
                return "00:00";

            var span = TimeSpan.FromSeconds(DurationSeconds);
            return $"{span.Minutes:D2}:{span.Seconds:D2}";
        }
    }

    public string FormattedViews => ViewCount switch
    {
        >= 1_000_000 => $"{ViewCount / 1_000_000d:0.#}M",
        >= 1_000 => $"{ViewCount / 1_000d:0.#}K",
        _ => ViewCount.ToString()
    };
}
