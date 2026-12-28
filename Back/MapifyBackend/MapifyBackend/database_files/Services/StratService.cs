using MapifyBackend.Sketches;
using MapifyBackend.Utility;
using MapifyBackend.Utility.DTOs;
using MapifyBackend.Utility.Enums;

namespace MapifyBackend.database_files;

/// <summary>
/// Service layer for managing strategies (strats) and their relations.
/// Acts as a mediator between the application logic and the database service.
/// </summary>
public class StratService
{
    private readonly DatabaseService _dbService;
    private readonly SketchService _sketchService;

    /// <summary>
    /// Initializes a new instance of the <see cref="StratService"/> class.
    /// </summary>
    /// <param name="databaseService">The database service used for data persistence.</param>
    /// <param name="sketchService">The sketch validator.</param>
    public StratService(DatabaseService databaseService, SketchService sketchService)
    {
        _dbService = databaseService;
        _sketchService = sketchService;
    }

    /// <summary>
    /// Creates a new strategy and saves it to the database.
    /// </summary>
    /// <param name="name">The name of the strategy.</param>
    /// <param name="videoUrl">The URL of the strategy's video guide.</param>
    /// <param name="mapName">The name of the map this strategy belongs to.</param>
    /// <param name="bombsiteId">Optional ID of the bombsite this strategy targets; must belong to the map.</param>
    /// <exception cref="ArgumentException">Thrown when the specified map name or bombsite ID does not exist in the database.</exception>
    /// <exception cref="ValidationException">Thrown when the bombsite does not belong to the map.</exception>
    public async Task<int> CreateStrat(StratRequest request)
    {
        int? mapId = await GetMapIdByName(request.MapName);

        if (mapId == null)
            throw new ArgumentException($"Map '{request.MapName}' does not exist");

        await ValidateBombsiteForMap(request.BombsiteId, mapId.Value);
        var side = Enum.Parse<Side>(request.Side!);
        List<int> categoryIds = request.CategoryIds?.Distinct().ToList() ?? [];
        List<int> operatorIds = request.OperatorIds?.Distinct().ToList() ?? [];
        await ValidateRelationSides(side, categoryIds, operatorIds);
        await _sketchService.Validate(request.Sketch, mapId.Value);
        string videoUrl = InputValidator.NormalizeVideoUrl(request.VideoUrl);
        InputValidator.ValidateStrategyContent(videoUrl, request.Description, request.Sketch, request.StartSec, request.EndSec);

        Strat strat = new Strat(request.Name, videoUrl, mapId.Value, request.Description)
        {
            BombsiteId = request.BombsiteId,
            Side = side,
            Sketch = request.Sketch,
            StartSec = request.StartSec,
            EndSec = request.EndSec
        };
        return await _dbService.AddStrat(strat, categoryIds, operatorIds);
    }

    /// <summary>
    /// Validates that a bombsite exists and belongs to the given map.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when the bombsite does not exist.</exception>
    /// <exception cref="ValidationException">Thrown when the bombsite belongs to a different map.</exception>
    private async Task ValidateBombsiteForMap(int? bombsiteId, int mapId)
    {
        if (!bombsiteId.HasValue)
            return;

        Bombsite? bombsite = await _dbService.GetBombsiteById(bombsiteId.Value);
        if (bombsite == null)
            throw new ArgumentException($"Bombsite by id {bombsiteId.Value} does not exist");

        if (bombsite.MapId != mapId)
            throw new ValidationException($"Bombsite {bombsiteId.Value} does not belong to map {mapId}");
    }

    /// <summary>
    /// Retrieves the ID of a map by its name.
    /// </summary>
    /// <param name="mapName">The name of the map to search for.</param>
    /// <returns>The map ID if found; otherwise, null.</returns>
    public async Task<int?> GetMapIdByName(string mapName)
    {
        return await _dbService.GetMapIdByName(mapName);
    }

    /// <summary>
    /// Retrieves a single strategy by its unique identifier.
    /// </summary>
    /// <param name="id">The ID of the strategy.</param>
    /// <returns>The <see cref="Strat"/> object if found; otherwise, null.</returns>
    public async Task<Strat?> GetStrat(int id)
    {
        return await _dbService.GetStratById(id);
    }

    /// <summary>
    /// Retrieves a single strategy with its map, categories, and operators.
    /// </summary>
    /// <param name="id">The ID of the strategy.</param>
    /// <returns>A <see cref="StratDetail"/> object if found; otherwise, null.</returns>
    public async Task<StratDetail?> GetStratDetail(int id)
    {
        return await _dbService.GetStratDetailById(id);
    }

    /// <summary>
    /// Retrieves all strategies available in the database.
    /// </summary>
    /// <returns>A list of all <see cref="Strat"/> objects.</returns>
    public async Task<List<Strat>> GetAllStrats()
    {
        return await _dbService.GetStratsFiltered(null, null, null, null);
    }

    /// <summary>
    /// Retrieves all strategies enriched with map, side, categories, and operators.
    /// </summary>
    /// <returns>A list of <see cref="StratSummary"/> objects.</returns>
    public async Task<List<StratSummary>> GetStratsSummary()
    {
        return await _dbService.GetStratsSummary();
    }

    /// <summary>
    /// Retrieves strategies filtered by optional criteria.
    /// </summary>
    /// <param name="name">Optional case-insensitive substring match on strategy name.</param>
    /// <param name="mapId">Optional filter by map ID.</param>
    /// <param name="categoryId">Optional filter by assigned category ID.</param>
    /// <param name="operatorId">Optional filter by assigned operator ID.</param>
    /// <returns>A list of strategies matching the provided filters.</returns>
    public async Task<List<Strat>> GetStratsFiltered(string? name, int? mapId, int? categoryId, int? operatorId)
    {
        return await _dbService.GetStratsFiltered(name, mapId, categoryId, operatorId);
    }

    /// <summary>
    /// Deletes a strategy by its ID if it exists.
    /// </summary>
    /// <param name="id">The ID of the strategy to delete.</param>
    /// <returns>True if the strategy was found and successfully deleted; otherwise, false.</returns>
    public async Task<bool> DeleteStrat(int id)
    {
        var strat = await GetStrat(id);
        if (strat == null) return false;

        await _dbService.DeleteStrat(id);
        return true;
    }

    /// <summary>
    /// Fully replaces an existing strategy.
    /// </summary>
    /// <param name="id">The ID of the strategy to update.</param>
    /// <param name="request">The update request containing new values.</param>
    /// <returns>True if the strategy was found and updated; otherwise, false.</returns>
    /// <exception cref="ArgumentException">Thrown when the specified map name does not exist.</exception>
    public async Task<bool> UpdateStrat(int id, StratUpdateRequest request)
    {
        var existing = await GetStrat(id);
        if (existing == null) return false;

        int? mapId = await GetMapIdByName(request.MapName);
        if (mapId == null)
            throw new ArgumentException($"Map '{request.MapName}' does not exist");

        await ValidateBombsiteForMap(request.BombsiteId, mapId.Value);
        var side = Enum.Parse<Side>(request.Side!);
        List<int> categoryIds = request.CategoryIds?.Distinct().ToList()
            ?? await _dbService.GetStratCategoryIds(id);
        List<int> operatorIds = request.OperatorIds?.Distinct().ToList()
            ?? await _dbService.GetStratOperatorIds(id);
        await ValidateRelationSides(side, categoryIds, operatorIds);

        existing.Name = request.Name;
        existing.VideoUrl = InputValidator.NormalizeVideoUrl(request.VideoUrl);
        existing.MapId = mapId.Value;
        existing.Description = request.Description;
        existing.BombsiteId = request.BombsiteId;
        existing.Side = side;
        existing.Sketch = request.Sketch;
        existing.StartSec = request.StartSec;
        existing.EndSec = request.EndSec;
        InputValidator.ValidateStrategyContent(
            existing.VideoUrl,
            existing.Description,
            existing.Sketch,
            existing.StartSec,
            existing.EndSec);
        await _sketchService.Validate(existing.Sketch, existing.MapId);

        return await _dbService.UpdateStrat(
            existing,
            request.CategoryIds is null ? null : categoryIds,
            request.OperatorIds is null ? null : operatorIds);
    }

    /// <summary>
    /// Partially updates an existing strategy. Only provided values are changed.
    /// </summary>
    /// <param name="id">The ID of the strategy to patch.</param>
    /// <param name="request">The patch request containing optional new values.</param>
    /// <returns>True if the strategy was found and updated; otherwise, false.</returns>
    /// <exception cref="ArgumentException">Thrown when the specified map name does not exist.</exception>
    public async Task<bool> PatchStrat(int id, StratPatchRequest request)
    {
        var existing = await GetStrat(id);
        if (existing == null) return false;

        if (request.MapName != null)
        {
            int? mapId = await GetMapIdByName(request.MapName);
            if (mapId == null)
                throw new ArgumentException($"Map '{request.MapName}' does not exist");

            bool mapChanged = existing.MapId != mapId.Value;
            existing.MapId = mapId.Value;
            if (mapChanged && !request.BombsiteId.HasValue)
                existing.BombsiteId = null;
        }

        if (request.BombsiteId.HasValue)
        {
            await ValidateBombsiteForMap(request.BombsiteId, existing.MapId);
            existing.BombsiteId = request.BombsiteId;
        }

        if (request.Name != null)
            existing.Name = request.Name;

        if (request.VideoUrlProvided)
            existing.VideoUrl = InputValidator.NormalizeVideoUrl(request.VideoUrl);

        if (request.StartSecProvided)
            existing.StartSec = request.StartSec;

        if (request.EndSecProvided)
            existing.EndSec = request.EndSec;

        if (request.Description != null)
            existing.Description = request.Description;

        if (request.Side is not null)
            existing.Side = Enum.Parse<Side>(request.Side);
        if (request.Sketch is not null)
            existing.Sketch = request.Sketch;

        List<int> categoryIds = request.CategoryIds?.Distinct().ToList()
            ?? await _dbService.GetStratCategoryIds(id);
        List<int> operatorIds = request.OperatorIds?.Distinct().ToList()
            ?? await _dbService.GetStratOperatorIds(id);
        await ValidateRelationSides(existing.Side, categoryIds, operatorIds);
        InputValidator.ValidateStrategyContent(
            existing.VideoUrl,
            existing.Description,
            existing.Sketch,
            existing.StartSec,
            existing.EndSec);
        await _sketchService.Validate(existing.Sketch, existing.MapId);

        return await _dbService.UpdateStrat(
            existing,
            request.CategoryIds is null ? null : categoryIds,
            request.OperatorIds is null ? null : operatorIds);
    }

    /// <summary>Replaces or clears a published strategy sketch after validating it against the strategy map.</summary>
    public async Task<bool> UpdateSketch(int id, SketchDocument? sketch)
    {
        Strat? existing = await GetStrat(id);
        if (existing is null) return false;
        await _sketchService.Validate(sketch, existing.MapId);
        return await _dbService.UpdateStratSketch(id, sketch);
    }

    private async Task ValidateRelationSides(
        Side? side,
        IReadOnlyCollection<int> categoryIds,
        IReadOnlyCollection<int> operatorIds)
    {
        if (side is null)
        {
            if (categoryIds.Count > 0 || operatorIds.Count > 0)
                throw new ValidationException("A strategy with category or operator relations must have an explicit side");
            return;
        }

        List<Category> categories = await _dbService.GetCategoriesByIds(categoryIds.ToList());
        if (categories.Count != categoryIds.Count)
            throw new ArgumentException("One or more selected categories do not exist");
        if (categories.Any(category => category.Side != side.Value))
            throw new ValidationException($"All selected categories must belong to {side.Value}");

        List<Operator> operators = await _dbService.GetOperatorsByIds(operatorIds.ToList());
        if (operators.Count != operatorIds.Count)
            throw new ArgumentException("One or more selected operators do not exist");
        if (operators.Any(op => op.Side != side.Value))
            throw new ValidationException($"All selected operators must belong to {side.Value}");
    }

    /// <summary>
    /// Links an existing strategy to an existing category.
    /// </summary>
    /// <param name="stratId">The ID of the strategy.</param>
    /// <param name="categoryId">The ID of the category.</param>
    /// <exception cref="ArgumentException">Thrown when either the strategy ID or the category ID is invalid.</exception>
    public async Task AssignStratToCategory(int stratId, int categoryId)
    {
        Strat? strat = await _dbService.GetStratById(stratId);
        if (strat == null)
            throw new ArgumentException($"No strat by id {stratId}");

        Category? category = await _dbService.GetCategoryById(categoryId);
        if (category == null)
            throw new ArgumentException($"No category by id {categoryId}");

        if (strat.Side is null || category.Side != strat.Side.Value)
            throw new ValidationException($"Category {categoryId} does not match the strategy side");

        await _dbService.AssignStratToCategory(stratId, categoryId);
    }

    /// <summary>
    /// Retrieves all strategies that belong to a specific category.
    /// </summary>
    /// <param name="categoryId">The ID of the category.</param>
    /// <returns>A list of <see cref="Strat"/> objects if the category exists; otherwise, null.</returns>
    public async Task<List<Strat>?> GetStratsByCategory(int categoryId)
    {
        if (await _dbService.GetCategoryById(categoryId) == null)
        {
            return null;
        }
        return await _dbService.GetStratsByCategory(categoryId);
    }

    /// <summary>
    /// Retrieves all strategies that belong to a specific map.
    /// </summary>
    /// <param name="mapId">The ID of the map.</param>
    /// <returns>A list of <see cref="Strat"/> objects for the map.</returns>
    public async Task<List<Strat>?> GetStratsByMapId(int mapId)
    {
        return await _dbService.StratsByMapId(mapId);
    }

    /// <summary>
    /// Retrieves all strategies that use a specific operator.
    /// </summary>
    /// <param name="operatorId">The ID of the operator.</param>
    /// <returns>A list of <see cref="Strat"/> objects using the operator.</returns>
    public async Task<List<Strat>?> GetStratsByOperatorId(int operatorId)
    {
        return await _dbService.StratsByOperator(operatorId);
    }

    /// <summary>
    /// Removes a category assignment from a strategy.
    /// </summary>
    /// <param name="stratId">The ID of the strategy.</param>
    /// <param name="categoryId">The ID of the category.</param>
    /// <returns>True if the relation existed and was removed; otherwise, false.</returns>
    public async Task<bool> RemoveCategoryFromStrat(int stratId, int categoryId)
    {
        return await _dbService.RemoveCategoryFromStrat(stratId, categoryId);
    }
}
