using MapifyBackend.Utility;
using MapifyBackend.Utility.Enums;

namespace MapifyBackend.database_files;

/// <summary>
/// Service layer for managing operators and their assignment to strategies.
/// </summary>
public class OperatorService
{
    private readonly DatabaseService _db;

    /// <summary>
    /// Initializes a new instance of the <see cref="OperatorService"/> class.
    /// </summary>
    /// <param name="db">The database service used for data persistence.</param>
    public OperatorService(DatabaseService db)
    {
        _db = db;
    }

    /// <summary>
    /// Retrieves an operator by its ID.
    /// </summary>
    /// <param name="id">The operator ID.</param>
    /// <returns>The operator if found; otherwise, null.</returns>
    public async Task<Operator?> GetOperatorById(int id)
        => await _db.GetOperatorById(id);

    /// <summary>
    /// Retrieves all operators in the system.
    /// </summary>
    /// <returns>A list of all operators.</returns>
    public async Task<List<Operator>> GetAllOperators()
        => await _db.GetAllOperators();

    /// <summary>
    /// Retrieves the ID of an operator by its exact name.
    /// </summary>
    /// <param name="name">The operator name.</param>
    /// <returns>The operator ID if found; otherwise, null.</returns>
    public async Task<int?> GetOperatorIdByName(string name)
        => await _db.GetOperatorIdByName(name);

    public async Task<int> AddOperator(string name, Side side)
    {
        if (await _db.OperatorNameExists(name))
            throw new ConflictException($"Operator name '{name}' already exists");

        return await _db.AddOperator(new Operator(name, side));
    }

    public async Task<bool> UpdateOperator(int id, string name, Side side)
    {
        Operator? existing = await _db.GetOperatorById(id);
        if (existing == null) return false;

        if (await _db.OperatorNameExists(name, id))
            throw new ConflictException($"Operator name '{name}' already exists");

        if (existing.Side != side && await _db.IsOperatorUsed(id))
            throw new ConflictException(
                "Cannot change operator side while it is used by a public strat or pending submission");

        return await _db.UpdateOperator(new Operator(id, name, side));
    }

    public async Task<bool> DeleteOperator(int id)
    {
        if (await _db.GetOperatorById(id) == null) return false;

        if (await _db.IsOperatorUsed(id))
            throw new ConflictException(
                "Cannot delete operator while it is used by a public strat or pending submission. Remove those assignments first.");

        return await _db.DeleteOperator(id);
    }

    /// <summary>
    /// Assigns an operator to a strategy.
    /// </summary>
    /// <param name="stratId">The strategy ID.</param>
    /// <param name="operatorId">The operator ID.</param>
    /// <returns>
    /// True if the operator was assigned; false if the operator does not exist,
    /// the relation already exists, or a database constraint fails.
    /// </returns>
    public async Task<bool> AssignOperatorToStrat(int stratId, int operatorId)
    {
        Operator? op = await _db.GetOperatorById(operatorId);
        Strat? strat = await _db.GetStratById(stratId);
        if (op == null || strat == null || strat.Side is null || op.Side != strat.Side.Value)
            return false;

        if (await _db.IsOperatorAssignedToStrat(stratId, operatorId))
            return false;

        return await _db.AssignOperatorToStrat(stratId, operatorId);
    }

    /// <summary>
    /// Removes an operator from a strategy.
    /// </summary>
    /// <param name="stratId">The strategy ID.</param>
    /// <param name="operatorId">The operator ID.</param>
    /// <returns>True if the relation existed and was removed; otherwise, false.</returns>
    public async Task<bool> RemoveOperatorFromStrat(int stratId, int operatorId)
    {
        return await _db.RemoveOperatorFromStrat(stratId, operatorId);
    }
}
