using MapifyBackend.Sketches;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;

namespace MapifyBackend.Utility;

public class ValidationException : Exception
{
    public ValidationException(string message) : base(message) { }
}

public static class InputValidator
{
    private static void ValidateString(string value, string fieldName, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ValidationException($"{fieldName} is required");

        if (value.Length > maxLength)
            throw new ValidationException($"{fieldName} must be less than {maxLength} characters");
    }

    private static void ValidateOptionalString(string? value, string fieldName, int maxLength = 500)
    {
        if (value is null)
            return;

        if (string.IsNullOrWhiteSpace(value))
            throw new ValidationException($"{fieldName} cannot be empty when provided");

        if (value.Length > maxLength)
            throw new ValidationException($"{fieldName} must be less than {maxLength} characters");
    }

    public static void ValidateStratRequest(StratRequest request)
    {
        ValidateString(request.Name, "Name", 100);
        ValidateVideoUrl(request.VideoUrl);
        ValidateStrategyContent(request.VideoUrl, request.Description, request.Sketch, request.StartSec, request.EndSec);
        ValidateString(request.MapName, "MapName", 100);
        ValidateBombsiteId(request.BombsiteId);
        ValidateSide(request.Side);
        ValidateRelationIds(request.CategoryIds, "CategoryIds");
        ValidateRelationIds(request.OperatorIds, "OperatorIds");
    }

    public static void ValidateStratUpdateRequest(StratUpdateRequest request)
    {
        ValidateString(request.Name, "Name", 100);
        ValidateVideoUrl(request.VideoUrl);
        ValidateStrategyContent(request.VideoUrl, request.Description, request.Sketch, request.StartSec, request.EndSec);
        ValidateString(request.MapName, "MapName", 100);
        ValidateBombsiteId(request.BombsiteId);
        ValidateSide(request.Side);
        ValidateRelationIds(request.CategoryIds, "CategoryIds");
        ValidateRelationIds(request.OperatorIds, "OperatorIds");

        if (request.Description is { Length: > 1000 })
            throw new ValidationException("Description must be less than 1000 characters");
    }

    public static void ValidateStratPatchRequest(StratPatchRequest request)
    {
        ValidateOptionalString(request.Name, "Name", 100);
        ValidateVideoUrl(request.VideoUrl);
        ValidateTimecodes(request.StartSec, request.EndSec);
        ValidateOptionalString(request.MapName, "MapName", 100);
        ValidateBombsiteId(request.BombsiteId);
        if (request.Side is not null) ValidateSide(request.Side);
        ValidateRelationIds(request.CategoryIds, "CategoryIds");
        ValidateRelationIds(request.OperatorIds, "OperatorIds");

        if (request.Description is { Length: > 1000 })
            throw new ValidationException("Description must be less than 1000 characters");
    }

    public static string NormalizeVideoUrl(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    public static void ValidateVideoUrl(string? value)
    {
        if (value is { Length: > 500 })
            throw new ValidationException("VideoUrl must be less than 500 characters");

        string normalized = NormalizeVideoUrl(value);
        if (normalized.Length == 0)
            return;

        if (!Uri.TryCreate(normalized, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new ValidationException("VideoUrl must be an absolute HTTP or HTTPS URL");
        }
    }

    public static void ValidateTimecodes(double? startSec, double? endSec)
    {
        if (startSec is not null && (!double.IsFinite(startSec.Value) || startSec < 0))
            throw new ValidationException("StartSec must be a finite number greater than or equal to 0");

        if (endSec is not null && (!double.IsFinite(endSec.Value) || endSec <= 0))
            throw new ValidationException("EndSec must be a finite number greater than 0");

        if (endSec is not null && endSec <= (startSec ?? 0))
            throw new ValidationException("EndSec must be greater than StartSec");
    }

    public static void ValidateStrategyContent(
        string? videoUrl,
        string? description,
        SketchDocument? sketch,
        double? startSec,
        double? endSec)
    {
        ValidateTimecodes(startSec, endSec);
        string normalizedVideoUrl = NormalizeVideoUrl(videoUrl);
        if (normalizedVideoUrl.Length == 0 && (startSec is not null || endSec is not null))
            throw new ValidationException("Timecodes require a video URL.");

        if (normalizedVideoUrl.Length == 0
            && string.IsNullOrWhiteSpace(description)
            && sketch is not { Elements.Count: > 0 })
        {
            throw new ValidationException("Provide a video URL, a sketch, or a non-empty description.");
        }
    }

    public static void ValidateMapRequest(MapRequest request)
    {
        ValidateString(request.Name, "Name", 100);
    }

    public static void ValidateBombsiteRequest(BombsiteRequest request)
    {
        ValidateString(request.Name, "Name", 100);
    }

    private static void ValidateBombsiteId(int? bombsiteId)
    {
        if (bombsiteId is <= 0)
            throw new ValidationException("BombsiteId must be a positive ID");
    }

    private static void ValidateSide(string? side)
    {
        if (side is not "Attack" and not "Defense")
            throw new ValidationException("Side is required and must be either 'Attack' or 'Defense'");
    }

    private static void ValidateRelationIds(IEnumerable<int>? ids, string fieldName)
    {
        if (ids?.Any(id => id <= 0) == true)
            throw new ValidationException($"{fieldName} must contain only positive IDs");
    }

    public static void ValidateCategoryRequest(CategoryRequest request)
    {
        ValidateReferenceRequest(request.Name, request.Side);
        request.Name = request.Name.Trim();
    }

    public static void ValidateOperatorRequest(OperatorRequest request)
    {
        ValidateReferenceRequest(request.Name, request.Side);
        request.Name = request.Name.Trim();
    }

    private static void ValidateReferenceRequest(string name, string side)
    {
        ValidateString(name, "Name", 100);
        ValidateString(side, "Side", 7);
        if (side != "Attack" && side != "Defense")
        {
            throw new ValidationException("Side must be only 'Attack' or 'Defense'");
        }
    }

    public static void ValidateStratSubmissionRequest(StratSubmissionRequest request)
    {
        ValidateString(request.Name, "Name", 100);
        ValidateVideoUrl(request.VideoUrl);
        ValidateStrategyContent(request.VideoUrl, request.Description, request.Sketch, request.StartSec, request.EndSec);
        ValidateSide(request.Side);

        if (request.MapId <= 0)
            throw new ValidationException("MapId must be a positive ID");

        ValidateBombsiteId(request.BombsiteId);

        if (request.Description is { Length: > 1000 })
            throw new ValidationException("Description must be less than 1000 characters");

        ValidateSubmissionRelationCount(request.CategoryIds, "CategoryIds", SubmissionLimits.MaxCategoryIds);
        ValidateSubmissionRelationCount(request.OperatorIds, "OperatorIds", SubmissionLimits.MaxOperatorIds);

        if (request.CategoryIds.Any(id => id <= 0))
            throw new ValidationException("CategoryIds must contain only positive IDs");

        if (request.OperatorIds.Any(id => id <= 0))
            throw new ValidationException("OperatorIds must contain only positive IDs");
    }

    private static void ValidateSubmissionRelationCount(IReadOnlyCollection<int> ids, string fieldName, int maximum)
    {
        if (ids.Count > maximum)
            throw new ValidationException($"{fieldName} must contain at most {maximum} IDs");
    }

    public static void ValidateCategorySubmissionRequest(CategorySubmissionRequest request)
    {
        ValidateCategoryRequest(new CategoryRequest
        {
            Name = request.Name,
            Side = request.Side
        });
    }
}
