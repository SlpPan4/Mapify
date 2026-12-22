using System.Text.Json;
using System.Text.Json.Serialization;

namespace MapifyBackend.Sketches;

/// <summary>Version 1 constructor document stored with a strategy in layout-pixel coordinates.</summary>
public class SketchDocument
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxSerializedBytes = 256 * 1024;
    public const int MaxElements = 200;
    public const int MaxElementIdLength = 64;
    public const int MaxNoteLength = 500;
    public const double MinScale = 0.1;
    public const double MaxScale = 10;
    public const double MinRotation = -360;
    public const double MaxRotation = 360;

    public int SchemaVersion { get; set; }
    public int LayoutId { get; set; }
    public SketchCanvas Canvas { get; set; } = null!;
    public List<SketchElement> Elements { get; set; } = [];
}

/// <summary>The immutable pixel dimensions of the referenced map layout.</summary>
public class SketchCanvas
{
    public int Width { get; set; }
    public int Height { get; set; }
}

/// <summary>Base type for versioned sketch elements. Only operator and note are supported in schema 1.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(OperatorSketchElement), "operator")]
[JsonDerivedType(typeof(NoteSketchElement), "note")]
public abstract class SketchElement
{
    public string Id { get; set; } = null!;
    public double X { get; set; }
    public double Y { get; set; }
}

/// <summary>An operator icon or initials placeholder; it is independent of strategy filter relations.</summary>
public sealed class OperatorSketchElement : SketchElement
{
    public int OperatorId { get; set; }
    public int? AssetId { get; set; }
    [JsonConverter(typeof(SketchOperatorRoleJsonConverter))]
    public SketchOperatorRole? Role { get; set; }
    public double Scale { get; set; } = 1;
    public double Rotation { get; set; }
}

/// <summary>A plain-text annotation placed on the canvas.</summary>
public sealed class NoteSketchElement : SketchElement
{
    public string Text { get; set; } = null!;
}

public enum SketchOperatorRole
{
    Friendly,
    Enemy,
    Neutral
}

public sealed class SketchOperatorRoleJsonConverter : JsonStringEnumConverter<SketchOperatorRole>
{
    public SketchOperatorRoleJsonConverter()
        : base(JsonNamingPolicy.CamelCase)
    {
    }
}

/// <summary>Moderator request that replaces a sketch or clears it when <see cref="Sketch"/> is null.</summary>
public class SketchUpdateRequest
{
    public SketchDocument? Sketch { get; set; }
}

internal static class SketchJson
{
    internal static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new JsonStringEnumConverter() }
    };

    internal static string Serialize(SketchDocument sketch)
        => JsonSerializer.Serialize(sketch, SerializerOptions);
}
