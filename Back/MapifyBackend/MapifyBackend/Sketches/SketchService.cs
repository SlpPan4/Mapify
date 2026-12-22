using System.Text;
using System.Text.Json;
using MapifyBackend.Utility;

namespace MapifyBackend.Sketches;

/// <summary>Validates schema 1 documents against immutable layouts and current reference metadata.</summary>
public class SketchService
{
    private readonly database_files.DatabaseService _db;

    public SketchService(database_files.DatabaseService db)
    {
        _db = db;
    }

    public async Task Validate(SketchDocument? sketch, int mapId)
    {
        if (sketch is null) return;
        if (sketch.SchemaVersion != SketchDocument.CurrentSchemaVersion)
            throw new ValidationException($"Sketch schemaVersion must be {SketchDocument.CurrentSchemaVersion}");

        int byteCount;
        try
        {
            byteCount = Encoding.UTF8.GetByteCount(SketchJson.Serialize(sketch));
        }
        catch (JsonException ex)
        {
            throw new ValidationException($"Sketch contains invalid data: {ex.Message}");
        }
        if (byteCount > SketchDocument.MaxSerializedBytes)
            throw new ValidationException($"Sketch must not exceed {SketchDocument.MaxSerializedBytes} UTF-8 bytes");

        if (sketch.Elements is null || sketch.Elements.Count > SketchDocument.MaxElements)
            throw new ValidationException($"Sketch must contain at most {SketchDocument.MaxElements} elements");
        if (sketch.Canvas is null)
            throw new ValidationException("Sketch canvas is required");

        database_files.MapLayout? layout = await _db.GetMapLayoutById(sketch.LayoutId);
        if (layout is null || layout.MapId != mapId)
            throw new ValidationException("Sketch layoutId must reference a layout belonging to the strategy map");
        if (sketch.Canvas.Width != layout.Width || sketch.Canvas.Height != layout.Height)
            throw new ValidationException($"Sketch canvas must match the layout dimensions {layout.Width}x{layout.Height}");

        var elementIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (SketchElement element in sketch.Elements)
        {
            if (string.IsNullOrWhiteSpace(element.Id)
                || element.Id.Length > SketchDocument.MaxElementIdLength
                || !elementIds.Add(element.Id))
            {
                throw new ValidationException(
                    $"Every sketch element must have a non-empty unique ID of at most {SketchDocument.MaxElementIdLength} characters");
            }
            ValidatePoint(element.X, element.Y, layout.Width, layout.Height);

            switch (element)
            {
                case OperatorSketchElement operatorElement:
                    await ValidateOperator(operatorElement);
                    break;
                case NoteSketchElement noteElement:
                    ValidateNote(noteElement.Text);
                    break;
                default:
                    throw new ValidationException($"Unsupported sketch element type: {element.GetType().Name}");
            }
        }
    }

    private async Task ValidateOperator(OperatorSketchElement element)
    {
        if (element.OperatorId <= 0 || await _db.GetOperatorById(element.OperatorId) is null)
            throw new ValidationException($"Sketch operator {element.OperatorId} does not exist");

        if (element.AssetId is int assetId)
        {
            database_files.MediaAsset? asset = await _db.GetMediaAssetById(assetId);
            if (asset is null || asset.Kind != database_files.MediaAssetKinds.OperatorIcon)
                throw new ValidationException($"Sketch asset {assetId} must be an operator icon");
        }

        if (!double.IsFinite(element.Scale)
            || element.Scale < SketchDocument.MinScale
            || element.Scale > SketchDocument.MaxScale)
        {
            throw new ValidationException(
                $"Operator scale must be finite and between {SketchDocument.MinScale} and {SketchDocument.MaxScale}");
        }
        if (!double.IsFinite(element.Rotation)
            || element.Rotation < SketchDocument.MinRotation
            || element.Rotation > SketchDocument.MaxRotation)
        {
            throw new ValidationException(
                $"Operator rotation must be finite and between {SketchDocument.MinRotation} and {SketchDocument.MaxRotation} degrees");
        }
    }

    private static void ValidatePoint(double x, double y, int width, int height)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || x < 0 || y < 0 || x > width || y > height)
            throw new ValidationException("Sketch coordinates must be finite layout pixels inside the declared canvas");
    }

    private static void ValidateNote(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > SketchDocument.MaxNoteLength)
            throw new ValidationException(
                $"Sketch notes must contain between 1 and {SketchDocument.MaxNoteLength} characters");
        if (text.Any(character => char.IsControl(character) && character is not '\r' and not '\n' and not '\t'))
            throw new ValidationException("Sketch notes must contain plain text only");
    }
}
