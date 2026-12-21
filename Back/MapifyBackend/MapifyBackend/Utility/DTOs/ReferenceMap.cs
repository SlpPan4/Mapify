using MapifyBackend.database_files;

namespace MapifyBackend.Utility.DTOs;

/// <summary>
/// Map with its bombsites for the combined reference payload.
/// </summary>
public class ReferenceMap
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public List<Bombsite> Bombsites { get; set; } = [];
    public MapLayout? ActiveLayout { get; set; }
}
