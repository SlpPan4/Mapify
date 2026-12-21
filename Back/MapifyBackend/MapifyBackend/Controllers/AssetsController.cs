using MapifyBackend.Media;
using Microsoft.AspNetCore.Mvc;

namespace MapifyBackend.Controllers;

/// <summary>Public access to immutable media content by database asset ID.</summary>
[ApiController]
[Route("api/assets")]
public class AssetsController : ControllerBase
{
    private readonly MediaService _mediaService;

    public AssetsController(MediaService mediaService)
    {
        _mediaService = mediaService;
    }

    [HttpGet("{id:int}/content")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetContent(int id)
    {
        AssetContent? content = await _mediaService.GetAssetContent(id);
        if (content is null) return NotFound();

        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        Response.Headers.ETag = $"\"{content.Asset.Id}-{content.Asset.ByteSize}\"";
        return PhysicalFile(content.AbsolutePath, content.Asset.ContentType, enableRangeProcessing: true);
    }
}
