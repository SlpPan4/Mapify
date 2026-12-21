using Dapper;
using MapifyBackend.Sketches;
using Microsoft.Data.Sqlite;

namespace MapifyBackend.database_files;

public partial class DatabaseService
{
    public async Task<bool> UpdateStratSketch(int id, SketchDocument? sketch)
    {
        await using SqliteConnection db = await GetConnectionAsync();
        return await db.ExecuteAsync(
            "UPDATE strats SET sketch_json = @sketch WHERE id = @id",
            new { id, sketch }) > 0;
    }

    public async Task<bool> UpdatePendingStratSketch(int id, SketchDocument? sketch)
    {
        await using SqliteConnection db = await GetConnectionAsync();
        return await db.ExecuteAsync(
            "UPDATE pending_strat_submissions SET sketch_json = @sketch WHERE id = @id",
            new { id, sketch }) > 0;
    }
}
