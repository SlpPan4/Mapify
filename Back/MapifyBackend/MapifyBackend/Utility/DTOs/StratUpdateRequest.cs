using MapifyBackend.Sketches;
using MapifyBackend.Utility.DataNormalizingHelpers;

namespace MapifyBackend.Utility.DTOs;
using static StringHelper;

/// <summary>
/// Request model for fully replacing an existing strategy.
/// </summary>
public class StratUpdateRequest
{
    private string _mapName = string.Empty;

    public string Name { get; set; } = null!;
    public string? VideoUrl { get; set; }
    public string? Description { get; set; }
    public double? StartSec { get; set; }
    public double? EndSec { get; set; }
    public int? BombsiteId { get; set; }
    public string? Side { get; set; }
    public List<int>? CategoryIds { get; set; }
    public List<int>? OperatorIds { get; set; }
    public SketchDocument? Sketch { get; set; }

    public string MapName
    {
        get => _mapName;
        set => _mapName = Capitalize(value);
    }
}
