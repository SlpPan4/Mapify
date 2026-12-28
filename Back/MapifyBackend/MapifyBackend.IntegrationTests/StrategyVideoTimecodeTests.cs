using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MapifyBackend.database_files;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class StrategyVideoTimecodeTests : ControllerTestsBase
{
    private const string SharedVideoUrl = "https://www.tiktok.com/@user/video/7291234567890123456";

    [Fact]
    public async Task Create_SameVideoWithDifferentRangesAndMetadata_KeepsStrategiesIndependent()
    {
        int firstId = await CreateStrat(new StratRequest
        {
            Name = "First angle",
            VideoUrl = SharedVideoUrl,
            MapName = "Oregon",
            BombsiteId = 1,
            Side = "Attack",
            CategoryIds = [1],
            OperatorIds = [1],
            StartSec = 12.4,
            EndSec = 27
        });
        int secondId = await CreateStrat(new StratRequest
        {
            Name = "Second angle",
            VideoUrl = SharedVideoUrl,
            MapName = "Bank",
            BombsiteId = 11,
            Side = "Defense",
            CategoryIds = [5],
            OperatorIds = [5],
            StartSec = 40,
            EndSec = 52.5
        });

        Assert.NotEqual(firstId, secondId);
        StratDetail first = await GetDetail(firstId);
        StratDetail second = await GetDetail(secondId);
        Assert.Equal(12.4, first.StartSec);
        Assert.Equal(27, first.EndSec);
        Assert.Equal(40, second.StartSec);
        Assert.Equal(52.5, second.EndSec);
        Assert.Equal(SharedVideoUrl, first.VideoUrl);
        Assert.Equal(SharedVideoUrl, second.VideoUrl);
        Assert.Equal("Oregon", first.Map.Name);
        Assert.Equal("Bank", second.Map.Name);
        Assert.Equal(1, first.Bombsite?.Id);
        Assert.Equal(11, second.Bombsite?.Id);
        Assert.Equal("Attack", first.Side?.ToString());
        Assert.Equal("Defense", second.Side?.ToString());
        Assert.Equal([1], first.Categories.Select(category => category.Id));
        Assert.Equal([5], second.Categories.Select(category => category.Id));

        var summaries = await (await Client.GetAsync("/api/strats/summary"))
            .ReadApiResponseAsync<List<StratSummary>>();
        StratSummary firstSummary = Assert.Single(summaries!.Data!, summary => summary.Id == firstId);
        StratSummary secondSummary = Assert.Single(summaries.Data!, summary => summary.Id == secondId);
        Assert.Equal(first.StartSec, firstSummary.StartSec);
        Assert.Equal(first.EndSec, firstSummary.EndSec);
        Assert.Equal(second.StartSec, secondSummary.StartSec);
        Assert.Equal(second.EndSec, secondSummary.EndSec);
    }

    [Theory]
    [InlineData(0d, 27d)]
    [InlineData(12.4, null)]
    [InlineData(null, 27d)]
    public async Task Create_ValidTimecodeBoundaries_RoundTrips(double? startSec, double? endSec)
    {
        int id = await CreateStrat(ValidRequest(startSec, endSec));
        StratDetail detail = await GetDetail(id);
        Assert.Equal(startSec, detail.StartSec);
        Assert.Equal(endSec, detail.EndSec);
    }

    [Theory]
    [InlineData(-0.1, null)]
    [InlineData(12d, 12d)]
    [InlineData(12d, 11.9)]
    [InlineData(null, 0d)]
    [InlineData(null, -1d)]
    public async Task Create_InvalidTimecodes_ReturnsBadRequestWithoutWriting(double? startSec, double? endSec)
    {
        var response = await Client.PostAsJsonAsync("/api/strats", ValidRequest(startSec, endSec));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var strats = await (await Client.GetAsync("/api/strats")).ReadApiResponseAsync<List<Strat>>();
        Assert.Equal(10, strats?.Data?.Count);
    }

    [Theory]
    [InlineData("startSec", "NaN")]
    [InlineData("startSec", "Infinity")]
    [InlineData("endSec", "-Infinity")]
    public async Task Create_NonFiniteTimecodes_ReturnsBadRequestWithoutWriting(string field, string value)
    {
        string json = $$"""
            {"name":"Non-finite range","videoUrl":"https://example.com/video","mapName":"Oregon","side":"Attack","{{field}}":{{value}}}
            """;
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await Client.PostAsync("/api/strats", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var strats = await (await Client.GetAsync("/api/strats")).ReadApiResponseAsync<List<Strat>>();
        Assert.Equal(10, strats?.Data?.Count);
    }

    [Fact]
    public async Task PutAndPatch_ValidateEffectiveRangesAndAllowClearing()
    {
        int id = await CreateStrat(ValidRequest(12, 27));

        var invalidPatch = await PatchJson(id, """{"endSec":10}""");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPatch.StatusCode);
        StratDetail unchanged = await GetDetail(id);
        Assert.Equal(12, unchanged.StartSec);
        Assert.Equal(27, unchanged.EndSec);

        var put = await Client.PutAsJsonAsync($"/api/strats/{id}", new StratUpdateRequest
        {
            Name = "Replaced range",
            VideoUrl = SharedVideoUrl,
            MapName = "Oregon",
            Side = "Attack",
            StartSec = 2.5,
            EndSec = 8.5
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var invalidPut = await Client.PutAsJsonAsync($"/api/strats/{id}", new StratUpdateRequest
        {
            Name = "Invalid range",
            VideoUrl = SharedVideoUrl,
            MapName = "Oregon",
            Side = "Attack",
            StartSec = 9,
            EndSec = 8
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPut.StatusCode);

        var clear = await PatchJson(id, """{"startSec":null,"endSec":null}""");
        Assert.True(clear.StatusCode == HttpStatusCode.OK, await clear.Content.ReadAsStringAsync());
        StratDetail cleared = await GetDetail(id);
        Assert.Null(cleared.StartSec);
        Assert.Null(cleared.EndSec);
    }

    [Fact]
    public async Task SubmissionApproval_CopiesTimecodes()
    {
        var submission = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "Timed submission",
            VideoUrl = SharedVideoUrl,
            MapId = 1,
            Side = "Attack",
            Description = "Timed angle",
            StartSec = 12.5,
            EndSec = 27.5
        });
        Assert.Equal(HttpStatusCode.Created, submission.StatusCode);
        int submissionId = await ReadId(submission, "submissionId");

        var pending = await (await Client.GetAsync($"/api/submissions/admin/strats/{submissionId}"))
            .ReadApiResponseAsync<StratSubmission>();
        Assert.Equal(12.5, pending?.Data?.StartSec);
        Assert.Equal(27.5, pending?.Data?.EndSec);

        var approval = await Client.PostAsync($"/api/submissions/admin/strats/{submissionId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        int stratId = await ReadId(approval, "stratId");
        StratDetail detail = await GetDetail(stratId);
        Assert.Equal(12.5, detail.StartSec);
        Assert.Equal(27.5, detail.EndSec);
    }

    private static StratRequest ValidRequest(double? startSec, double? endSec)
    {
        return new StratRequest
        {
            Name = $"Timed strategy {Guid.NewGuid()}",
            VideoUrl = SharedVideoUrl,
            MapName = "Oregon",
            Side = "Attack",
            StartSec = startSec,
            EndSec = endSec
        };
    }

    private async Task<int> CreateStrat(StratRequest request)
    {
        var response = await Client.PostAsJsonAsync("/api/strats", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await ReadId(response, "stratId");
    }

    private async Task<HttpResponseMessage> PatchJson(int id, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await Client.PatchAsync($"/api/strats/{id}", content);
    }

    private async Task<StratDetail> GetDetail(int id)
    {
        var result = await (await Client.GetAsync($"/api/strats/{id}")).ReadApiResponseAsync<StratDetail>();
        return Assert.IsType<StratDetail>(result?.Data);
    }

    private static async Task<int> ReadId(HttpResponseMessage response, string property)
    {
        var result = await response.ReadApiResponseAsync<object>();
        return ((JsonElement)result!.Data!).GetProperty(property).GetInt32();
    }
}
