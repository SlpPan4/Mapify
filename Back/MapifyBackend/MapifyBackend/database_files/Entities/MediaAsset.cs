namespace MapifyBackend.database_files;

/// <summary>Metadata for an immutable image stored under the backend media root.</summary>
public class MediaAsset
{
    public int Id { get; set; }
    public string AssetKey { get; set; } = null!;
    public string Kind { get; set; } = null!;
    public string Origin { get; set; } = null!;
    public string StorageKey { get; set; } = null!;
    public string OriginalFilename { get; set; } = null!;
    public string ContentType { get; set; } = null!;
    public long ByteSize { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string? SourceUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public string ContentUrl => $"/api/assets/{Id}/content";
}

public static class MediaAssetKinds
{
    public const string MapLayout = "map_layout";
    public const string OperatorIcon = "operator_icon";
    public const string GadgetIcon = "gadget_icon";
    public const string SharedIcon = "shared_icon";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        MapLayout,
        OperatorIcon,
        GadgetIcon,
        SharedIcon
    };
}

public static class MediaAssetOrigins
{
    public const string RepositoryDefault = "repository_default";
    public const string AdminUpload = "admin_upload";
}
