namespace MapifyBackend.database_files;

/// <summary>An immutable, versioned map canvas backed by a media asset.</summary>
public class MapLayout
{
    public int Id { get; set; }
    public int MapId { get; set; }
    public int Version { get; set; }
    public int AssetId { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string ContentUrl => $"/api/assets/{AssetId}/content";
}
