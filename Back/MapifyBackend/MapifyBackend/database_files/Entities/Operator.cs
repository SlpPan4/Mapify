using MapifyBackend.Utility.Enums;

namespace MapifyBackend.database_files;

public class Operator
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public Side Side { get; set; }
    public int? IconAssetId { get; set; }
    public int? GadgetAssetId { get; set; }
    public string? IconUrl => IconAssetId is null ? null : $"/api/assets/{IconAssetId}/content";
    public string? GadgetIconUrl => GadgetAssetId is null ? null : $"/api/assets/{GadgetAssetId}/content";

    public Operator()
    {
        
    }

    public Operator(string name, Side side)
    {
        Name = name;
        Side = side;
    }

    public Operator(int id, string name, Side side)
    {
        Id = id;
        Name = name;
        Side = side;
    }

    public void SetId(int id)
    {

        Id = id;
    }

    public void SetName(string name)
    {
        Name = name;
    }

    public void SetSide(Side side)
    {
        Side = side;
    }
}