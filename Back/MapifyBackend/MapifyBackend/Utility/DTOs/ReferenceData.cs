using MapifyBackend.database_files;

namespace MapifyBackend.Utility.DTOs;

/// <summary>
/// Filter reference data returned in a single response.
/// </summary>
public class ReferenceData
{
    public List<ReferenceMap> Maps { get; set; } = [];
    public List<Category> Categories { get; set; } = [];
    public List<Operator> Operators { get; set; } = [];
}
