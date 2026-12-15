using MapifyBackend.Utility.DTOs;

namespace MapifyBackend.database_files;

/// <summary>
/// Service layer for the combined filter reference payload.
/// </summary>
public class ReferenceService
{
    private readonly MapService _mapService;
    private readonly BombsiteService _bombsiteService;
    private readonly CategoryService _categoryService;
    private readonly OperatorService _operatorService;

    public ReferenceService(
        MapService mapService,
        BombsiteService bombsiteService,
        CategoryService categoryService,
        OperatorService operatorService)
    {
        _mapService = mapService;
        _bombsiteService = bombsiteService;
        _categoryService = categoryService;
        _operatorService = operatorService;
    }

    public async Task<ReferenceData> GetReference()
    {
        var maps = await _mapService.GetAllMaps();
        var bombsites = await _bombsiteService.GetAllBombsites();
        var categories = await _categoryService.GetAllCategories();
        var operators = await _operatorService.GetAllOperators();

        var bombsitesByMapId = bombsites
            .GroupBy(b => b.MapId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return new ReferenceData
        {
            Maps = maps.Select(m => new ReferenceMap
            {
                Id = m.Id,
                Name = m.Name,
                Bombsites = bombsitesByMapId.TryGetValue(m.Id, out var mapBombsites)
                    ? mapBombsites
                    : []
            }).ToList(),
            Categories = categories,
            Operators = operators
        };
    }
}
