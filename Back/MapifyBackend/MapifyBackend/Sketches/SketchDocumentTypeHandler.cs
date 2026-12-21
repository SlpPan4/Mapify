using System.Data;
using System.Text.Json;
using Dapper;

namespace MapifyBackend.Sketches;

/// <summary>Converts typed sketch documents to JSON TEXT only at the Dapper database boundary.</summary>
public sealed class SketchDocumentTypeHandler : SqlMapper.TypeHandler<SketchDocument>
{
    public override void SetValue(IDbDataParameter parameter, SketchDocument? value)
    {
        parameter.Value = value is null ? DBNull.Value : SketchJson.Serialize(value);
    }

    public override SketchDocument? Parse(object value)
    {
        if (value is DBNull) return null;
        if (value is not string json)
            throw new InvalidDataException("Stored sketch data must be JSON text");
        return JsonSerializer.Deserialize<SketchDocument>(json, SketchJson.SerializerOptions)
            ?? throw new InvalidDataException("Stored sketch data cannot be null");
    }
}
