using MapifyBackend.database_files;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MapifyBackend.Controllers;

/// <summary>
/// Public combined reference data for map, side, bombsite, category, and operator filters.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class ReferenceController : ControllerBase
{
    private readonly ReferenceService _referenceService;

    public ReferenceController(ReferenceService referenceService)
    {
        _referenceService = referenceService;
    }

    /// <summary>
    /// Returns all maps with their bombsites, categories, and operators in one response.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ApiResponse<ReferenceData>))]
    public async Task<IActionResult> GetAll()
    {
        var reference = await _referenceService.GetReference();
        return Ok(ApiResponse.Success(reference));
    }
}
