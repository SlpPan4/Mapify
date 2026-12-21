using System.Text.Json;
using Dapper;
using MapifyBackend.database_files;
using Microsoft.Data.Sqlite;
using SkiaSharp;

namespace MapifyBackend.Media;

/// <summary>Imports repository-owned assets without replacing administrator choices.</summary>
public static class DefaultAssetImporter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static void Import(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string mediaRoot,
        string defaultsRoot)
    {
        string manifestPath = Path.Combine(defaultsRoot, "manifest.json");
        if (!File.Exists(manifestPath)) return;

        var manifest = JsonSerializer.Deserialize<DefaultManifest>(
            File.ReadAllText(manifestPath), JsonOptions)
            ?? throw new InvalidDataException("The default asset manifest is empty");
        if (manifest.SchemaVersion != 1)
            throw new InvalidDataException("Unsupported default asset manifest version");

        var storage = new MediaStorage(new MediaOptions { Root = mediaRoot });
        foreach (DefaultAssetEntry entry in manifest.Assets)
        {
            ImportAsset(connection, transaction, storage, defaultsRoot, entry);
        }
    }

    private static void ImportAsset(
        SqliteConnection connection,
        SqliteTransaction transaction,
        MediaStorage storage,
        string defaultsRoot,
        DefaultAssetEntry entry)
    {
        ValidateEntry(entry);
        string sourcePath = Path.GetFullPath(Path.Combine(defaultsRoot, entry.Path));
        string defaultsPrefix = Path.GetFullPath(defaultsRoot).TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!sourcePath.StartsWith(defaultsPrefix, StringComparison.Ordinal) || !File.Exists(sourcePath))
            throw new InvalidDataException($"Default asset file is missing or invalid: {entry.Path}");

        byte[] bytes = File.ReadAllBytes(sourcePath);
        using SKData data = SKData.CreateCopy(bytes);
        using SKCodec codec = SKCodec.Create(data)
            ?? throw new InvalidDataException($"Unknown default image format: {entry.Key}");
        using SKBitmap bitmap = SKBitmap.Decode(codec)
            ?? throw new InvalidDataException($"Invalid default image: {entry.Key}");
        if (bitmap.Width != entry.Width || bitmap.Height != entry.Height)
            throw new InvalidDataException($"Default asset dimensions do not match the manifest: {entry.Key}");
        string contentType = codec.EncodedFormat switch
        {
            SKEncodedImageFormat.Png => "image/png",
            SKEncodedImageFormat.Jpeg => "image/jpeg",
            SKEncodedImageFormat.Webp => "image/webp",
            _ => throw new InvalidDataException($"Unsupported default image format: {entry.Key}")
        };

        string storageKey = $"defaults/{entry.Path}";
        MediaAsset? asset = connection.QuerySingleOrDefault<MediaAsset>(
            """
            SELECT id, asset_key AS AssetKey, kind, origin, storage_key AS StorageKey,
                   original_filename AS OriginalFilename, content_type AS ContentType,
                   byte_size AS ByteSize, width, height, source_url AS SourceUrl,
                   created_at AS CreatedAt
            FROM media_assets WHERE asset_key = @key;
            """,
            new { key = entry.Key },
            transaction);

        if (asset is null)
        {
            if (!File.Exists(storage.GetAbsolutePath(storageKey)))
                storage.WriteNewFile(storageKey, bytes);
            int id = connection.QuerySingle<int>(
                """
                INSERT INTO media_assets (
                    asset_key, kind, origin, storage_key, original_filename,
                    content_type, byte_size, width, height, source_url)
                VALUES (
                    @key, @kind, @origin, @storageKey, @filename,
                    @contentType, @byteSize, @width, @height, @sourceUrl);
                SELECT last_insert_rowid();
                """,
                new
                {
                    key = entry.Key,
                    kind = entry.Kind,
                    origin = MediaAssetOrigins.RepositoryDefault,
                    storageKey,
                    filename = Path.GetFileName(entry.Path),
                    contentType,
                    byteSize = bytes.LongLength,
                    width = entry.Width,
                    height = entry.Height,
                    sourceUrl = entry.SourceUrl
                },
                transaction);
            asset = new MediaAsset { Id = id, StorageKey = storageKey };
        }
        else if (!File.Exists(storage.GetAbsolutePath(asset.StorageKey)))
        {
            storage.WriteNewFile(asset.StorageKey, bytes);
        }

        if (entry.Kind == MediaAssetKinds.MapLayout)
            LinkLayout(connection, transaction, entry, asset.Id);
        else if (entry.Kind is MediaAssetKinds.OperatorIcon or MediaAssetKinds.GadgetIcon)
            LinkOperatorIcon(connection, transaction, entry, asset.Id);
    }

    private static void LinkLayout(
        SqliteConnection connection,
        SqliteTransaction transaction,
        DefaultAssetEntry entry,
        int assetId)
    {
        int? mapId = connection.QuerySingleOrDefault<int?>(
            "SELECT id FROM maps WHERE name = @map COLLATE NOCASE",
            new { map = entry.Map }, transaction);
        if (mapId is null)
            throw new InvalidDataException($"Default layout references unknown map: {entry.Map}");

        bool layoutExists = connection.ExecuteScalar<int>(
            "SELECT COUNT(1) FROM map_layouts WHERE map_id = @mapId AND version = @version",
            new { mapId, version = entry.LayoutVersion }, transaction) > 0;
        if (layoutExists) return;

        bool hasActiveLayout = connection.ExecuteScalar<int>(
            "SELECT COUNT(1) FROM map_layouts WHERE map_id = @mapId AND is_active = 1",
            new { mapId }, transaction) > 0;
        connection.Execute(
            """
            INSERT INTO map_layouts (map_id, version, asset_id, width, height, is_active)
            VALUES (@mapId, @version, @assetId, @width, @height, @isActive);
            """,
            new
            {
                mapId,
                version = entry.LayoutVersion,
                assetId,
                width = entry.Width,
                height = entry.Height,
                isActive = !hasActiveLayout
            },
            transaction);
    }

    private static void LinkOperatorIcon(
        SqliteConnection connection,
        SqliteTransaction transaction,
        DefaultAssetEntry entry,
        int assetId)
    {
        string column = entry.Kind == MediaAssetKinds.OperatorIcon ? "icon_asset_id" : "gadget_asset_id";
        connection.Execute(
            $"""
            UPDATE operators
            SET {column} = @assetId
            WHERE name = @operator COLLATE NOCASE AND {column} IS NULL;
            """,
            new { assetId, @operator = entry.Operator },
            transaction);
    }

    private static void ValidateEntry(DefaultAssetEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Key)
            || !MediaAssetKinds.All.Contains(entry.Kind)
            || string.IsNullOrWhiteSpace(entry.Path)
            || Path.IsPathRooted(entry.Path)
            || entry.Path.Contains('\\')
            || entry.Path.Split('/').Any(segment => segment is "" or "." or "..")
            || entry.Width <= 0
            || entry.Height <= 0)
        {
            throw new InvalidDataException($"Invalid default asset manifest entry: {entry.Key}");
        }

        if (entry.Kind == MediaAssetKinds.MapLayout && (entry.Map is null || entry.LayoutVersion is null or <= 0))
            throw new InvalidDataException($"Default layout is incomplete: {entry.Key}");
        if (entry.Kind is MediaAssetKinds.OperatorIcon or MediaAssetKinds.GadgetIcon && entry.Operator is null)
            throw new InvalidDataException($"Default operator asset is incomplete: {entry.Key}");
    }

    private sealed class DefaultManifest
    {
        public int SchemaVersion { get; set; }
        public List<DefaultAssetEntry> Assets { get; set; } = [];
    }

    private sealed class DefaultAssetEntry
    {
        public string Key { get; set; } = null!;
        public string Kind { get; set; } = null!;
        public string Path { get; set; } = null!;
        public string? Map { get; set; }
        public int? LayoutVersion { get; set; }
        public string? Operator { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string? SourceUrl { get; set; }
    }
}
