using MapifyBackend.database_files;
using MapifyBackend.Sketches;
using MapifyBackend.Utility.Enums;

namespace MapifyBackend.Utility.DTOs;

/// <summary>
/// Detailed strategy response including map, categories, and operators.
/// </summary>
public class StratDetail
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? VideoUrl { get; set; }
    public string? Description { get; set; }
    public double? StartSec { get; set; }
    public double? EndSec { get; set; }
    public Map Map { get; set; } = null!;
    public Bombsite? Bombsite { get; set; }
    public Side? Side { get; set; }
    public SketchDocument? Sketch { get; set; }
    public List<Category> Categories { get; set; } = [];
    public List<Operator> Operators { get; set; } = [];
}
