using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class OperatorManagementTests : ControllerTestsBase
{
    [Fact]
    public async Task Create_TrimsNameAndReturnsCreatedOperator()
    {
        var response = await Client.PostAsJsonAsync("/api/operators", new OperatorRequest
        {
            Name = "  New Operator  ",
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        int id = ReadId(await response.Content.ReadFromJsonAsync<ApiResponse>(), "operatorId");
        var result = await (await Client.GetAsync($"/api/operators/{id}")).ReadApiResponseAsync<database_files.Operator>();
        Assert.Equal("New Operator", result?.Data?.Name);
    }

    [Fact]
    public async Task Update_UsedOperatorNameWithSameSide_Succeeds()
    {
        var response = await Client.PutAsJsonAsync("/api/operators/1", new OperatorRequest
        {
            Name = "Ash renamed",
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await (await Client.GetAsync("/api/operators/1")).ReadApiResponseAsync<database_files.Operator>();
        Assert.Equal("Ash renamed", result?.Data?.Name);
    }

    [Fact]
    public async Task Update_UnusedOperatorSide_Succeeds()
    {
        int id = await CreateOperator("Unused", "Attack");

        var response = await Client.PutAsJsonAsync($"/api/operators/{id}", new OperatorRequest
        {
            Name = "Unused",
            Side = "Defense"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("", "Attack")]
    [InlineData("   ", "Attack")]
    [InlineData("Valid", "attack")]
    [InlineData("Valid", "Support")]
    public async Task Create_InvalidNameOrSide_ReturnsBadRequest(string name, string side)
    {
        var response = await Client.PostAsJsonAsync("/api/operators", new OperatorRequest
        {
            Name = name,
            Side = side
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_NameOver100Characters_ReturnsBadRequest()
    {
        var response = await Client.PostAsJsonAsync("/api/operators", new OperatorRequest
        {
            Name = new string('a', 101),
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_MissingOperator_ReturnsNotFound()
    {
        var response = await Client.PutAsJsonAsync("/api/operators/9999", new OperatorRequest
        {
            Name = "Missing",
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_CaseInsensitiveDuplicate_ReturnsConflict()
    {
        var response = await Client.PostAsJsonAsync("/api/operators", new OperatorRequest
        {
            Name = "ash",
            Side = "Defense"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Update_CaseInsensitiveDuplicate_ReturnsConflict()
    {
        int id = await CreateOperator("Unique", "Attack");

        var response = await Client.PutAsJsonAsync($"/api/operators/{id}", new OperatorRequest
        {
            Name = "ASH",
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Update_PubliclyUsedOperatorSide_ReturnsConflict()
    {
        var response = await Client.PutAsJsonAsync("/api/operators/1", new OperatorRequest
        {
            Name = "Ash",
            Side = "Defense"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Cannot change operator side", await ReadError(response));
    }

    [Fact]
    public async Task UpdateAndDelete_PendingOnlyOperator_ReturnsConflict()
    {
        int id = await CreateOperator("Pending only", "Attack");
        var submission = new StratSubmissionRequest
        {
            Name = "Pending operator use",
            VideoUrl = "https://example.com/video",
            MapId = 1,
            Side = "Attack",
            OperatorIds = [id]
        };
        var submissionResponse = await Client.PostAsJsonAsync("/api/submissions/strats", submission);
        Assert.Equal(HttpStatusCode.Created, submissionResponse.StatusCode);

        var updateResponse = await Client.PutAsJsonAsync($"/api/operators/{id}", new OperatorRequest
        {
            Name = "Pending only",
            Side = "Defense"
        });
        var deleteResponse = await Client.DeleteAsync($"/api/operators/{id}");

        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, deleteResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_UnusedOperator_Succeeds()
    {
        int id = await CreateOperator("Delete me", "Defense");

        var response = await Client.DeleteAsync($"/api/operators/{id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/operators/{id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_PubliclyUsedOperator_ReturnsConflict()
    {
        var response = await Client.DeleteAsync("/api/operators/1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Cannot delete operator", await ReadError(response));
    }

    [Fact]
    public async Task Delete_MissingOperator_ReturnsNotFound()
    {
        var response = await Client.DeleteAsync("/api/operators/9999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Mutations_MissingOrWrongApiKey_ReturnUnauthorized()
    {
        using var keyless = Factory.CreateClient();
        using var wrongKey = Factory.CreateClient();
        wrongKey.DefaultRequestHeaders.Add(ApiKeyAuthMiddleware.HeaderName, "wrong-key");
        var request = new OperatorRequest { Name = "Unauthorized", Side = "Attack" };

        var createResponse = await keyless.PostAsJsonAsync("/api/operators", request);
        var updateResponse = await wrongKey.PutAsJsonAsync("/api/operators/1", request);
        var deleteResponse = await keyless.DeleteAsync("/api/operators/1");

        Assert.Equal(HttpStatusCode.Unauthorized, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deleteResponse.StatusCode);
    }

    private async Task<int> CreateOperator(string name, string side)
    {
        var response = await Client.PostAsJsonAsync("/api/operators", new OperatorRequest
        {
            Name = name,
            Side = side
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return ReadId(await response.Content.ReadFromJsonAsync<ApiResponse>(), "operatorId");
    }

    private static int ReadId(ApiResponse? response, string property)
    {
        Assert.NotNull(response?.Data);
        return ((JsonElement)response.Data).GetProperty(property).GetInt32();
    }

    private static async Task<string> ReadError(HttpResponseMessage response)
    {
        var result = await response.Content.ReadFromJsonAsync<ApiResponse>();
        return result?.Error ?? string.Empty;
    }
}
