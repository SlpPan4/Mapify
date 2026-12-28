using MapifyBackend.database_files;
using MapifyBackend.Utility.Enums;

namespace MapifyBackend.Utility.DTOs;

/// <summary>
/// Strategy list item enriched with map, side, categories, and operators.
/// </summary>
public class StratSummary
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
    public List<Category> Categories { get; set; } = [];
    public List<Operator> Operators { get; set; } = [];
}
