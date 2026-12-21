using Dapper;
using Microsoft.Data.Sqlite;

namespace MapifyBackend.database_files;

public sealed record UploadedLayout(MediaAsset Asset, MapLayout Layout);

public partial class DatabaseService
{
    private const string MediaAssetColumns = """
        id, asset_key AS AssetKey, kind, origin, storage_key AS StorageKey,
        original_filename AS OriginalFilename, content_type AS ContentType,
        byte_size AS ByteSize, width, height, source_url AS SourceUrl,
        created_at AS CreatedAt
        """;

    private const string MapLayoutColumns = """
        id, map_id AS MapId, version, asset_id AS AssetId, width, height,
        is_active AS IsActive, created_at AS CreatedAt
        """;

    public async Task<MediaAsset?> GetMediaAssetById(int id)
    {
        await using SqliteConnection db = await GetConnectionAsync();
        return await db.QuerySingleOrDefaultAsync<MediaAsset>(
            $"SELECT {MediaAssetColumns} FROM media_assets WHERE id = @id",
            new { id });
    }

    public async Task<MapLayout?> GetMapLayoutById(int id)
    {
        await using SqliteConnection db = await GetConnectionAsync();
        return await db.QuerySingleOrDefaultAsync<MapLayout>(
            $"SELECT {MapLayoutColumns} FROM map_layouts WHERE id = @id",
            new { id });
    }

    public async Task<List<MapLayout>> GetActiveMapLayouts()
    {
        await using SqliteConnection db = await GetConnectionAsync();
        return (await db.QueryAsync<MapLayout>(
            $"SELECT {MapLayoutColumns} FROM map_layouts WHERE is_active = 1")).ToList();
    }

    public async Task<UploadedLayout> AddUploadedLayout(MediaAsset asset, int mapId)
    {
        await using SqliteConnection db = await GetConnectionAsync();
        await using SqliteTransaction transaction = (SqliteTransaction)await db.BeginTransactionAsync();
        int version = await db.ExecuteScalarAsync<int>(
            "SELECT COALESCE(MAX(version), 0) + 1 FROM map_layouts WHERE map_id = @mapId",
            new { mapId }, transaction);

        MediaAsset savedAsset = await InsertMediaAsset(db, transaction, asset);
        await db.ExecuteAsync(
            "UPDATE map_layouts SET is_active = 0 WHERE map_id = @mapId",
            new { mapId }, transaction);
        var layoutParameters = new
        {
            mapId,
            version,
            assetId = savedAsset.Id,
            width = savedAsset.Width,
            height = savedAsset.Height
        };
        await db.ExecuteAsync(
            """
            INSERT INTO map_layouts (map_id, version, asset_id, width, height, is_active)
            VALUES (@mapId, @version, @assetId, @width, @height, 1);
            """,
            layoutParameters,
            transaction);
        int layoutId = await db.ExecuteScalarAsync<int>(
            "SELECT last_insert_rowid()", transaction: transaction);
        MapLayout layout = await db.QuerySingleAsync<MapLayout>(
            $"SELECT {MapLayoutColumns} FROM map_layouts WHERE id = @layoutId",
            new { layoutId }, transaction);

        await transaction.CommitAsync();
        return new UploadedLayout(savedAsset, layout);
    }

    public async Task<MediaAsset> AddOperatorMediaAsset(
        MediaAsset asset,
        int operatorId,
        bool gadget)
    {
        await using SqliteConnection db = await GetConnectionAsync();
        await using SqliteTransaction transaction = (SqliteTransaction)await db.BeginTransactionAsync();
        MediaAsset savedAsset = await InsertMediaAsset(db, transaction, asset);
        string column = gadget ? "gadget_asset_id" : "icon_asset_id";
        int updated = await db.ExecuteAsync(
            $"UPDATE operators SET {column} = @assetId WHERE id = @operatorId",
            new { assetId = savedAsset.Id, operatorId }, transaction);
        if (updated == 0)
            throw new ArgumentException($"Operator by id {operatorId} does not exist");

        await transaction.CommitAsync();
        return savedAsset;
    }

    private static async Task<MediaAsset> InsertMediaAsset(
        SqliteConnection db,
        SqliteTransaction transaction,
        MediaAsset asset)
    {
        var parameters = new
        {
            assetKey = asset.AssetKey,
            kind = asset.Kind,
            origin = asset.Origin,
            storageKey = asset.StorageKey,
            originalFilename = asset.OriginalFilename,
            contentType = asset.ContentType,
            byteSize = asset.ByteSize,
            width = asset.Width,
            height = asset.Height,
            sourceUrl = asset.SourceUrl
        };
        await db.ExecuteAsync(
            """
            INSERT INTO media_assets (
                asset_key, kind, origin, storage_key, original_filename,
                content_type, byte_size, width, height, source_url)
            VALUES (
                @assetKey, @kind, @origin, @storageKey, @originalFilename,
                @contentType, @byteSize, @width, @height, @sourceUrl);
            """,
            parameters,
            transaction);
        return await db.QuerySingleAsync<MediaAsset>(
            $"SELECT {MediaAssetColumns} FROM media_assets WHERE id = last_insert_rowid()",
            transaction: transaction);
    }
}
