using MapifyBackend.database_files;
using MapifyBackend.Utility;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using MapifyBackend.Utility.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MapifyBackend.Controllers;

/// <summary>
/// API for managing strategy categories.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class CategoriesController : ControllerBase
{
    private readonly CategoryService _categoryService;

    public CategoriesController(CategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    /// <summary>
    /// Returns all categories in the system.
    /// </summary>
    /// <returns>A list of all categories.</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ApiResponse<List<Category>>))]
    public async Task<IActionResult> GetAll()
    {
        var allCategories = await _categoryService.GetAllCategories();
        return Ok(ApiResponse.Success(allCategories));
    }

    /// <summary>
    /// Returns a category by ID.
    /// </summary>
    /// <param name="id">The category ID.</param>
    /// <returns>The category data if found.</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ApiResponse<Category>))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ApiResponse<object>))]
    public async Task<IActionResult> GetById(int id)
    {
        Category? category = await _categoryService.GetCategoryById(id);
        if (category == null)
        {
            return NotFound(ApiResponse.NotFound($"Category by ID {id} was not found"));
        }

        return Ok(ApiResponse.Success(category));
    }

    /// <summary>
    /// Creates a new category.
    /// </summary>
    /// <param name="request">The category creation request containing name and side.</param>
    /// <returns>The ID of the newly created category with a Location header.</returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(ApiResponse<object>))]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ApiResponse<object>))]
    public async Task<IActionResult> Create([FromBody] CategoryRequest request)
    {
        try
        {
            InputValidator.ValidateCategoryRequest(request);
            Side side = Enum.Parse<Side>(request.Side);
            int categoryId = await _categoryService.AddCategory(request.Name, side);
            return Created($"/api/categories/{categoryId}", ApiResponse.Created(new { categoryId }, "Category added"));
        }
        catch (ValidationException ex)
        {
            return BadRequest(ApiResponse.BadRequest(ex.Message));
        }
        catch (ConflictException ex)
        {
            return Conflict(ApiResponse.Failure(StatusCodes.Status409Conflict, ex.Message));
        }
        catch (Exception)
        {
            return BadRequest(ApiResponse.BadRequest("Error adding category"));
        }
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ApiResponse))]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ApiResponse<object>))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ApiResponse<object>))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ApiResponse<object>))]
    public async Task<IActionResult> Update(int id, [FromBody] CategoryRequest request)
    {
        try
        {
            InputValidator.ValidateCategoryRequest(request);
            Side side = Enum.Parse<Side>(request.Side);
            if (!await _categoryService.UpdateCategory(id, request.Name, side))
                return NotFound(ApiResponse.NotFound($"Category by ID {id} was not found"));

            return Ok(ApiResponse.SuccessMessage("Category updated"));
        }
        catch (ValidationException ex)
        {
            return BadRequest(ApiResponse.BadRequest(ex.Message));
        }
        catch (ConflictException ex)
        {
            return Conflict(ApiResponse.Failure(StatusCodes.Status409Conflict, ex.Message));
        }
    }

    /// <summary>
    /// Deletes a category by ID.
    /// </summary>
    /// <param name="id">The category ID.</param>
    /// <returns>A success message if the category was deleted.</returns>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ApiResponse))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ApiResponse<object>))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ApiResponse<object>))]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            if (!await _categoryService.DeleteCategory(id))
                return NotFound(ApiResponse.NotFound($"Category by id {id} was not found"));

            return Ok(ApiResponse.SuccessMessage("Category deleted"));
        }
        catch (ConflictException ex)
        {
            return Conflict(ApiResponse.Failure(StatusCodes.Status409Conflict, ex.Message));
        }
    }

    /// <summary>
    /// Returns the name of a category by ID.
    /// </summary>
    /// <param name="id">The category ID.</param>
    /// <returns>An object containing the category name.</returns>
    [HttpGet("category_name/{id}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ApiResponse<object>))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ApiResponse<object>))]
    public async Task<IActionResult> GetName(int id)
    {
        string? name = await _categoryService.GetCategoryNameById(id);
        if (name == null)
            return NotFound(ApiResponse.NotFound($"Category by id {id} was not found"));

        return Ok(ApiResponse.Success(new { name }));
    }
}
