using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class CategoryManagementTests : ControllerTestsBase
{
    [Fact]
    public async Task Update_UsedCategoryNameWithSameSide_Succeeds()
    {
        var response = await Client.PutAsJsonAsync("/api/categories/1", new CategoryRequest
        {
            Name = "  Rush renamed  ",
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await (await Client.GetAsync("/api/categories/1")).ReadApiResponseAsync<database_files.Category>();
        Assert.Equal("Rush renamed", result?.Data?.Name);
    }

    [Fact]
    public async Task Update_UnusedCategorySide_Succeeds()
    {
        int id = await CreateCategory("Unused category", "Attack");

        var response = await Client.PutAsJsonAsync($"/api/categories/{id}", new CategoryRequest
        {
            Name = "Unused category",
            Side = "Defense"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Update_PubliclyUsedCategorySide_ReturnsConflict()
    {
        var response = await Client.PutAsJsonAsync("/api/categories/1", new CategoryRequest
        {
            Name = "Rush",
            Side = "Defense"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.Contains("Cannot change category side", result?.Error);
    }

    [Fact]
    public async Task Update_PendingOnlyCategorySide_ReturnsConflict()
    {
        int id = await CreateCategory("Pending category", "Attack");
        var submissionResponse = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "Pending category use",
            VideoUrl = "https://example.com/video",
            MapId = 1,
            Side = "Attack",
            CategoryIds = [id]
        });
        Assert.Equal(HttpStatusCode.Created, submissionResponse.StatusCode);

        var response = await Client.PutAsJsonAsync($"/api/categories/{id}", new CategoryRequest
        {
            Name = "Pending category",
            Side = "Defense"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_UnusedCategory_Succeeds()
    {
        int id = await CreateCategory("Delete category", "Attack");

        var response = await Client.DeleteAsync($"/api/categories/{id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/categories/{id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_PubliclyUsedCategory_ReturnsConflictAndPreservesCategory()
    {
        var response = await Client.DeleteAsync("/api/categories/1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.Contains("Cannot delete category", result?.Error);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/api/categories/1")).StatusCode);
    }

    [Fact]
    public async Task Delete_PendingOnlyCategory_ReturnsConflictAndPreservesCategory()
    {
        int id = await CreateCategory("Pending delete category", "Attack");
        var submissionResponse = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "Pending category deletion guard",
            VideoUrl = "https://example.com/video",
            MapId = 1,
            Side = "Attack",
            CategoryIds = [id]
        });
        Assert.Equal(HttpStatusCode.Created, submissionResponse.StatusCode);

        var response = await Client.DeleteAsync($"/api/categories/{id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync($"/api/categories/{id}")).StatusCode);
    }

    [Theory]
    [InlineData("", "Attack")]
    [InlineData("   ", "Attack")]
    [InlineData("Valid", "attack")]
    [InlineData("Valid", "Support")]
    public async Task Update_InvalidNameOrSide_ReturnsBadRequest(string name, string side)
    {
        var response = await Client.PutAsJsonAsync("/api/categories/1", new CategoryRequest
        {
            Name = name,
            Side = side
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_NameOver100Characters_ReturnsBadRequest()
    {
        var response = await Client.PutAsJsonAsync("/api/categories/1", new CategoryRequest
        {
            Name = new string('a', 101),
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_MissingCategory_ReturnsNotFound()
    {
        var response = await Client.PutAsJsonAsync("/api/categories/9999", new CategoryRequest
        {
            Name = "Missing",
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateAndUpdate_CaseInsensitiveDuplicate_ReturnsConflict()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/categories", new CategoryRequest
        {
            Name = "rush",
            Side = "Attack"
        });
        int id = await CreateCategory("Unique category", "Attack");
        var updateResponse = await Client.PutAsJsonAsync($"/api/categories/{id}", new CategoryRequest
        {
            Name = "RUSH",
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.Conflict, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
    }

    [Fact]
    public async Task Update_MissingOrWrongApiKey_ReturnsUnauthorized()
    {
        using var keyless = Factory.CreateClient();
        using var wrongKey = Factory.CreateClient();
        wrongKey.DefaultRequestHeaders.Add(ApiKeyAuthMiddleware.HeaderName, "wrong-key");
        var request = new CategoryRequest { Name = "Unauthorized", Side = "Attack" };

        var missingKeyResponse = await keyless.PutAsJsonAsync("/api/categories/1", request);
        var wrongKeyResponse = await wrongKey.PutAsJsonAsync("/api/categories/1", request);

        Assert.Equal(HttpStatusCode.Unauthorized, missingKeyResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongKeyResponse.StatusCode);
    }

    private async Task<int> CreateCategory(string name, string side)
    {
        var response = await Client.PostAsJsonAsync("/api/categories", new CategoryRequest
        {
            Name = name,
            Side = side
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.NotNull(result?.Data);
        return ((JsonElement)result.Data).GetProperty("categoryId").GetInt32();
    }
}
