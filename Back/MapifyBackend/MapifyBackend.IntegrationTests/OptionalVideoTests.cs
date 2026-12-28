using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dapper;
using MapifyBackend.database_files;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using Microsoft.Data.Sqlite;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class OptionalVideoTests : ControllerTestsBase
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BlankVideoUrl_IsAcceptedNormalizedAndReturnedAsNull(string? videoUrl)
    {
        var create = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Description only",
            VideoUrl = videoUrl,
            Description = "A written strategy is sufficient",
            MapName = "Oregon",
            Side = "Attack"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        int id = await ReadId(create, "stratId");
        Assert.Null((await GetDetail(id)).VideoUrl);

        var update = await Client.PutAsJsonAsync("/api/strats/1", new StratUpdateRequest
        {
            Name = "Updated without video",
            VideoUrl = videoUrl,
            Description = "Updated written plan",
            MapName = "Coastline",
            Side = "Attack"
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Null((await GetDetail(1)).VideoUrl);

        var patch = await Client.PatchAsJsonAsync("/api/strats/1", new StratPatchRequest
        {
            VideoUrl = videoUrl
        });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Null((await GetDetail(1)).VideoUrl);

        var submission = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "Submission without video",
            VideoUrl = videoUrl,
            Description = "Written submission",
            MapId = 1,
            Side = "Attack"
        });
        Assert.Equal(HttpStatusCode.Created, submission.StatusCode);
        int submissionId = await ReadId(submission, "submissionId");
        var pending = await (await Client.GetAsync($"/api/submissions/admin/strats/{submissionId}"))
            .ReadApiResponseAsync<StratSubmission>();
        Assert.Null(pending?.Data?.VideoUrl);
    }

    [Fact]
    public async Task PatchNullVideoUrl_ClearsPreviouslySetVideo()
    {
        var response = await Client.PatchAsJsonAsync("/api/strats/1", new StratPatchRequest
        {
            VideoUrl = null
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null((await GetDetail(1)).VideoUrl);
    }

    [Fact]
    public async Task DescriptionOnlyAndVideoOnlyStrategies_CanBothBeCreated()
    {
        var descriptionOnly = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Written only",
            Description = "No video needed",
            MapName = "Oregon",
            Side = "Attack"
        });
        var videoOnly = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Video only",
            VideoUrl = "https://example.com/video",
            MapName = "Oregon",
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.Created, descriptionOnly.StatusCode);
        Assert.Equal(HttpStatusCode.Created, videoOnly.StatusCode);
        Assert.Null((await GetDetail(await ReadId(descriptionOnly, "stratId"))).VideoUrl);
    }

    [Fact]
    public async Task CompletelyEmptyStrategyAndSubmission_ReturnBadRequestWithoutWriting()
    {
        var create = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Empty content",
            MapName = "Oregon",
            Side = "Attack"
        });
        var submission = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "Empty submission",
            MapId = 1,
            Side = "Attack",
            Description = ""
        });

        await AssertContentInvariant(create);
        await AssertContentInvariant(submission);
        var strats = await (await Client.GetAsync("/api/strats")).ReadApiResponseAsync<List<Strat>>();
        var pending = await (await Client.GetAsync("/api/submissions/admin/strats"))
            .ReadApiResponseAsync<List<StratSubmission>>();
        Assert.Equal(10, strats?.Data?.Count);
        Assert.Equal(6, pending?.Data?.Count);
    }

    [Fact]
    public async Task TimecodesWithoutVideo_AreRejectedOnEveryMutation()
    {
        var create = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Invalid create",
            Description = "Description",
            StartSec = 10,
            MapName = "Oregon",
            Side = "Attack"
        });
        var update = await Client.PutAsJsonAsync("/api/strats/1", new StratUpdateRequest
        {
            Name = "Invalid update",
            Description = "Description",
            StartSec = 10,
            MapName = "Coastline",
            Side = "Attack"
        });
        var patch = await Client.PatchAsJsonAsync("/api/strats/1", new StratPatchRequest
        {
            VideoUrl = null,
            StartSec = 10
        });
        var submission = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "Invalid submission",
            Description = "Description",
            StartSec = 10,
            MapId = 1,
            Side = "Attack"
        });

        foreach (HttpResponseMessage response in new[] { create, update, patch, submission })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse>();
            Assert.Equal("Timecodes require a video URL.", result?.Error);
        }
    }

    [Fact]
    public async Task ClearingTimedVideo_RequiresClearingTimecodesToo()
    {
        var create = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Timed strategy",
            VideoUrl = "https://example.com/video",
            Description = "Written fallback",
            StartSec = 10,
            EndSec = 20,
            MapName = "Oregon",
            Side = "Attack"
        });
        int id = await ReadId(create, "stratId");
        StratDetail created = await GetDetail(id);
        Assert.Equal(10, created.StartSec);
        Assert.Equal(20, created.EndSec);

        var invalid = await PatchJson(id, """{"videoUrl":null}""");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var valid = await PatchJson(id, """{"videoUrl":null,"startSec":null,"endSec":null}""");
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        StratDetail detail = await GetDetail(id);
        Assert.Null(detail.VideoUrl);
        Assert.Null(detail.StartSec);
        Assert.Null(detail.EndSec);
    }

    [Fact]
    public async Task ApprovingDescriptionOnlySubmission_CreatesStrategyWithNullVideo()
    {
        var submission = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "No-video approval",
            Description = "Written strategy",
            MapId = 1,
            Side = "Attack"
        });
        int submissionId = await ReadId(submission, "submissionId");

        var approval = await Client.PostAsync($"/api/submissions/admin/strats/{submissionId}/approve", null);

        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        Assert.Null((await GetDetail(await ReadId(approval, "stratId"))).VideoUrl);
    }

    [Fact]
    public async Task ApprovalRejectsLegacyPendingTimecodesWithoutVideoAndKeepsSubmission()
    {
        await using var db = new SqliteConnection($"Data Source={Factory.DatabasePath}");
        await db.OpenAsync();
        int submissionId = await db.QuerySingleAsync<int>(
            """
            INSERT INTO pending_strat_submissions
                (name, video_url, map_id, description, side, start_sec)
            VALUES ('Invalid legacy pending', '', 1, 'Written plan', 'Attack', 10);
            SELECT last_insert_rowid();
            """);

        var approval = await Client.PostAsync($"/api/submissions/admin/strats/{submissionId}/approve", null);

        Assert.Equal(HttpStatusCode.BadRequest, approval.StatusCode);
        var result = await approval.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.Equal("Timecodes require a video URL.", result?.Error);
        Assert.Equal(1, await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM pending_strat_submissions WHERE id = @submissionId", new { submissionId }));
    }

    [Fact]
    public async Task ApprovalRejectsLegacyPendingMalformedVideoUrlAndKeepsSubmission()
    {
        await using var db = new SqliteConnection($"Data Source={Factory.DatabasePath}");
        await db.OpenAsync();
        int submissionId = await db.QuerySingleAsync<int>(
            """
            INSERT INTO pending_strat_submissions
                (name, video_url, map_id, description, side)
            VALUES ('Invalid legacy URL', 'javascript:alert(1)', 1, 'Written plan', 'Attack');
            SELECT last_insert_rowid();
            """);

        var approval = await Client.PostAsync($"/api/submissions/admin/strats/{submissionId}/approve", null);

        Assert.Equal(HttpStatusCode.BadRequest, approval.StatusCode);
        var result = await approval.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.Equal("VideoUrl must be an absolute HTTP or HTTPS URL", result?.Error);
        Assert.Equal(1, await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM pending_strat_submissions WHERE id = @submissionId", new { submissionId }));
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
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var result = await response.ReadApiResponseAsync<object>();
        return ((JsonElement)result!.Data!).GetProperty(property).GetInt32();
    }

    private static async Task AssertContentInvariant(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.Equal("Provide a video URL, a sketch, or a non-empty description.", result?.Error);
    }
}
