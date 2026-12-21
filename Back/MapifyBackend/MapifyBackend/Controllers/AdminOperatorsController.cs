using MapifyBackend.database_files;
using MapifyBackend.Media;
using MapifyBackend.Utility;
using MapifyBackend.Utility.Api;
using Microsoft.AspNetCore.Mvc;

namespace MapifyBackend.Controllers;

/// <summary>Administrator uploads for operator and gadget icons.</summary>
[ApiController]
[Route("api/admin/operators")]
[Produces("application/json")]
public class AdminOperatorsController : ControllerBase
{
    private readonly MediaService _mediaService;

    public AdminOperatorsController(MediaService mediaService)
    {
        _mediaService = mediaService;
    }

    [HttpPost("{id:int}/icon")]
    public Task<IActionResult> UploadIcon(int id, IFormFile file)
        => Upload(id, file, gadget: false);

    [HttpPost("{id:int}/gadget-icon")]
    public Task<IActionResult> UploadGadgetIcon(int id, IFormFile file)
        => Upload(id, file, gadget: true);

    private async Task<IActionResult> Upload(int id, IFormFile file, bool gadget)
    {
        try
        {
            MediaAsset asset = await _mediaService.UploadOperatorIcon(id, file, gadget);
            string message = gadget ? "Gadget icon uploaded" : "Operator icon uploaded";
            return Ok(ApiResponse.Success(asset, message));
        }
        catch (ValidationException ex)
        {
            return BadRequest(ApiResponse.BadRequest(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse.NotFound(ex.Message));
        }
    }
}
