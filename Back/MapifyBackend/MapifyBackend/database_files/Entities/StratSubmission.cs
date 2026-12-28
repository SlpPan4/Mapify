using MapifyBackend.Sketches;
using MapifyBackend.Utility.Enums;

namespace MapifyBackend.database_files;

public class StratSubmission
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? VideoUrl { get; set; }
    public int MapId { get; set; }
    public string? Description { get; set; }
    public double? StartSec { get; set; }
    public double? EndSec { get; set; }
    public int? BombsiteId { get; set; }
    public Side? Side { get; set; }
    public SketchDocument? Sketch { get; set; }
    public DateTime SubmittedAt { get; set; }
    public List<int> CategoryIds { get; set; } = [];
    public List<int> OperatorIds { get; set; } = [];

    public StratSubmission()
    {
    }

    public StratSubmission(
        string name,
        string? videoUrl,
        int mapId,
        Side side,
        string? description,
        List<int> categoryIds,
        List<int> operatorIds,
        int? bombsiteId = null)
    {
        Name = name;
        VideoUrl = videoUrl;
        MapId = mapId;
        Side = side;
        Description = description;
        CategoryIds = categoryIds;
        OperatorIds = operatorIds;
        BombsiteId = bombsiteId;
    }
}
