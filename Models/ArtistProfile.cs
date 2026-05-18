namespace MauiApp1.Models;

public class ArtistProfile
{
    public int DatabaseId { get; set; }
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string DisplayName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public string AccentHex { get; set; } = "#2563EB";
    public string AvatarPath { get; set; } = string.Empty;
    public bool IsVerifiedArtist { get; set; }
    public int MonthlyListeners { get; set; }
    public int Followers { get; set; }
    public bool IsFollowed { get; set; }

    public string Initials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(DisplayName))
                return "AR";

            var parts = DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length switch
            {
                0 => "AR",
                1 => parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant(),
                _ => $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}"
            };
        }
    }

    public string FormattedListeners => MonthlyListeners switch
    {
        >= 1_000_000 => $"{MonthlyListeners / 1_000_000d:0.#}M monthly listeners",
        >= 1_000 => $"{MonthlyListeners / 1_000d:0.#}K monthly listeners",
        _ => $"{MonthlyListeners} monthly listeners"
    };

    public string FollowButtonText => IsFollowed ? "Following" : "Follow";
}
