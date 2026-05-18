namespace MauiApp1.Models;

public class PlaylistSummary
{
    public int DatabaseId { get; set; }
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int TrackCount { get; set; }
    public string AccentHex { get; set; } = "#2563EB";
    public bool IsEditable { get; set; }
}
