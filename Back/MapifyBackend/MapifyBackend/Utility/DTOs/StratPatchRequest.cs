using MapifyBackend.Sketches;
using MapifyBackend.Utility.DataNormalizingHelpers;
using System.Text.Json.Serialization;

namespace MapifyBackend.Utility.DTOs;
using static StringHelper;

/// <summary>
/// Request model for partially updating a strategy.
/// All properties are nullable; only provided values are updated.
/// </summary>
public class StratPatchRequest
{
    private string? _mapName;
    private string? _videoUrl;
    private double? _startSec;
    private double? _endSec;

    public string? Name { get; set; }

    public string? VideoUrl
    {
        get => _videoUrl;
        set
        {
            _videoUrl = value;
            VideoUrlProvided = true;
        }
    }

    public double? StartSec
    {
        get => _startSec;
        set
        {
            _startSec = value;
            StartSecProvided = true;
        }
    }

    public double? EndSec
    {
        get => _endSec;
        set
        {
            _endSec = value;
            EndSecProvided = true;
        }
    }

    [JsonIgnore]
    public bool VideoUrlProvided { get; private set; }

    [JsonIgnore]
    public bool StartSecProvided { get; private set; }

    [JsonIgnore]
    public bool EndSecProvided { get; private set; }

    public string? Description { get; set; }
    public int? BombsiteId { get; set; }
    public string? Side { get; set; }
    public List<int>? CategoryIds { get; set; }
    public List<int>? OperatorIds { get; set; }
    public SketchDocument? Sketch { get; set; }

    public string? MapName
    {
        get => _mapName;
        set => _mapName = value is null ? null : Capitalize(value);
    }
}
