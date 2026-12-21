using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MapifyBackend.database_files;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using MapifyBackend.Utility.Enums;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class StrategySideTests : ControllerTestsBase
{
    [Fact]
    public async Task SeededStrategiesAndSubmissions_ExposeStoredSide()
    {
        var strat = await (await Client.GetAsync("/api/strats/1")).ReadApiResponseAsync<StratDetail>();
        var pending = await (await Client.GetAsync("/api/submissions/admin/strats/4"))
            .ReadApiResponseAsync<StratSubmission>();

        Assert.Equal(Side.Attack, strat?.Data?.Side);
        Assert.Equal(Side.Defense, pending?.Data?.Side);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("attack")]
    [InlineData("Support")]
    public async Task CreateStrat_MissingOrInvalidSide_ReturnsBadRequest(string? side)
    {
        var response = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Invalid side",
            VideoUrl = "https://example.com",
            MapName = "Oregon",
            Side = side
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateStrat_PersistsSideAndRelationsTogether()
    {
        var response = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Defense setup",
            VideoUrl = "https://example.com",
            MapName = "Oregon",
            Side = "Defense",
            CategoryIds = [5],
            OperatorIds = [5]
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        int id = ReadId(await response.Content.ReadFromJsonAsync<ApiResponse>(), "stratId");
        var result = await (await Client.GetAsync($"/api/strats/{id}")).ReadApiResponseAsync<StratDetail>();
        Assert.Equal(Side.Defense, result?.Data?.Side);
        Assert.Equal([5], result?.Data?.Categories.Select(category => category.Id));
        Assert.Equal([5], result?.Data?.Operators.Select(op => op.Id));
    }

    [Fact]
    public async Task CreateStrat_CrossSideRelations_ReturnsBadRequestWithoutCreatingStrategy()
    {
        var response = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Cross-side strategy",
            VideoUrl = "https://example.com",
            MapName = "Oregon",
            Side = "Attack",
            CategoryIds = [5]
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var strats = await (await Client.GetAsync("/api/strats?name=Cross-side"))
            .ReadApiResponseAsync<List<Strat>>();
        Assert.Empty(strats?.Data ?? []);
    }

    [Fact]
    public async Task UpdateStrat_SideAndRelationsChangeAtomically()
    {
        var response = await Client.PutAsJsonAsync("/api/strats/1", new StratUpdateRequest
        {
            Name = "Converted defense strategy",
            VideoUrl = "https://example.com",
            MapName = "Coastline",
            Side = "Defense",
            CategoryIds = [5],
            OperatorIds = [5]
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await (await Client.GetAsync("/api/strats/1")).ReadApiResponseAsync<StratDetail>();
        Assert.Equal(Side.Defense, result?.Data?.Side);
        Assert.Equal([5], result?.Data?.Categories.Select(category => category.Id));
        Assert.Equal([5], result?.Data?.Operators.Select(op => op.Id));
    }

    [Fact]
    public async Task UpdateStrat_SideChangeWithLegacyRelations_IsRejectedWithoutPartialUpdate()
    {
        var response = await Client.PutAsJsonAsync("/api/strats/1", new StratUpdateRequest
        {
            Name = "Must not be saved",
            VideoUrl = "https://example.com/changed",
            MapName = "Coastline",
            Side = "Defense"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var result = await (await Client.GetAsync("/api/strats/1")).ReadApiResponseAsync<StratDetail>();
        Assert.Equal("Cool Ash Rush", result?.Data?.Name);
        Assert.Equal(Side.Attack, result?.Data?.Side);
        Assert.Equal([1], result?.Data?.Categories.Select(category => category.Id));
        Assert.Equal([1], result?.Data?.Operators.Select(op => op.Id));
    }

    [Fact]
    public async Task CategoryAndOperatorAssignmentEndpoints_RejectCrossSideRelations()
    {
        var categoryResponse = await Client.PostAsync("/api/strats/assign/strat/1/category/5", null);
        var operatorResponse = await Client.PostAsync("/api/operators/5/assign/1", null);

        Assert.Equal(HttpStatusCode.BadRequest, categoryResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, operatorResponse.StatusCode);
        var result = await (await Client.GetAsync("/api/strats/1")).ReadApiResponseAsync<StratDetail>();
        Assert.Equal([1], result?.Data?.Categories.Select(category => category.Id));
        Assert.Equal([1], result?.Data?.Operators.Select(op => op.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Defense")]
    public async Task SubmitStrat_MissingOrMismatchedSide_ReturnsBadRequest(string? side)
    {
        var response = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "Invalid submission side",
            VideoUrl = "https://example.com",
            MapId = 1,
            Side = side,
            CategoryIds = [1],
            OperatorIds = [1]
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SubmitStratAndApproval_PreserveExplicitSide()
    {
        var submitResponse = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "Defense submission",
            VideoUrl = "https://example.com",
            MapId = 1,
            Side = "Defense",
            CategoryIds = [5],
            OperatorIds = [5]
        });
        Assert.Equal(HttpStatusCode.Created, submitResponse.StatusCode);
        int submissionId = ReadId(await submitResponse.Content.ReadFromJsonAsync<ApiResponse>(), "submissionId");

        var pending = await (await Client.GetAsync($"/api/submissions/admin/strats/{submissionId}"))
            .ReadApiResponseAsync<StratSubmission>();
        Assert.Equal(Side.Defense, pending?.Data?.Side);

        var approveResponse = await Client.PostAsync(
            $"/api/submissions/admin/strats/{submissionId}/approve", null);
        int stratId = ReadId(await approveResponse.Content.ReadFromJsonAsync<ApiResponse>(), "stratId");
        var strat = await (await Client.GetAsync($"/api/strats/{stratId}")).ReadApiResponseAsync<StratDetail>();
        Assert.Equal(Side.Defense, strat?.Data?.Side);
    }

    [Fact]
    public async Task Summary_UsesStoredSideWithoutRelations()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Defense without filters",
            VideoUrl = "https://example.com",
            MapName = "Oregon",
            Side = "Defense"
        });
        int id = ReadId(await createResponse.Content.ReadFromJsonAsync<ApiResponse>(), "stratId");

        var summary = await (await Client.GetAsync("/api/strats/summary"))
            .ReadApiResponseAsync<List<StratSummary>>();
        var strat = Assert.Single(summary?.Data ?? [], item => item.Id == id);
        Assert.Equal(Side.Defense, strat.Side);
        Assert.Empty(strat.Categories);
        Assert.Empty(strat.Operators);
    }

    private static int ReadId(ApiResponse? response, string property)
    {
        Assert.NotNull(response?.Data);
        return ((JsonElement)response.Data).GetProperty(property).GetInt32();
    }
}
