using System.Net;
using System.Net.Http.Json;
using System.Text;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using MapifyBackend.database_files;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class VideoUrlValidationTests : ControllerTestsBase
{
    [Theory]
    [InlineData("youtube.com/watch?v=abc123")]
    [InlineData("not a url")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///tmp/video.mp4")]
    [InlineData("ftp://example.com/video.mp4")]
    public async Task InvalidUrl_IsRejectedByEveryMutationWithoutWritingToDatabase(string videoUrl)
    {
        var createResponse = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = "Invalid create URL",
            VideoUrl = videoUrl,
            MapName = "Oregon",
            Side = "Attack"
        });
        var updateResponse = await Client.PutAsJsonAsync("/api/strats/1", new StratUpdateRequest
        {
            Name = "Invalid update URL",
            VideoUrl = videoUrl,
            MapName = "Coastline",
            Side = "Attack"
        });
        var patchResponse = await Client.PatchAsJsonAsync("/api/strats/1", new StratPatchRequest
        {
            VideoUrl = videoUrl
        });
        var submissionResponse = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = "Invalid submission URL",
            VideoUrl = videoUrl,
            MapId = 1,
            Side = "Attack"
        });

        await AssertVideoUrlBadRequest(createResponse);
        await AssertVideoUrlBadRequest(updateResponse);
        await AssertVideoUrlBadRequest(patchResponse);
        await AssertVideoUrlBadRequest(submissionResponse);

        var strat = await (await Client.GetAsync("/api/strats/1")).ReadApiResponseAsync<StratDetail>();
        var strats = await (await Client.GetAsync("/api/strats")).ReadApiResponseAsync<List<Strat>>();
        var pending = await (await Client.GetAsync("/api/submissions/admin/strats"))
            .ReadApiResponseAsync<List<StratSubmission>>();
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", strat?.Data?.VideoUrl);
        Assert.Equal(10, strats?.Data?.Count);
        Assert.Equal(6, pending?.Data?.Count);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc123")]
    [InlineData("https://www.tiktok.com/@user/video/1234567890")]
    [InlineData("https://www.instagram.com/p/abc123/")]
    [InlineData("http://cdn.example.com/videos/strat.mp4")]
    public async Task ValidAbsoluteHttpUrls_AreAcceptedByEveryMutation(string videoUrl)
    {
        var createResponse = await Client.PostAsJsonAsync("/api/strats", new StratRequest
        {
            Name = $"Valid create URL {Guid.NewGuid()}",
            VideoUrl = videoUrl,
            MapName = "Oregon",
            Side = "Attack"
        });
        var updateResponse = await Client.PutAsJsonAsync("/api/strats/1", new StratUpdateRequest
        {
            Name = "Valid update URL",
            VideoUrl = videoUrl,
            MapName = "Coastline",
            Side = "Attack"
        });
        var patchResponse = await Client.PatchAsJsonAsync("/api/strats/1", new StratPatchRequest
        {
            VideoUrl = videoUrl
        });
        var submissionResponse = await Client.PostAsJsonAsync("/api/submissions/strats", new StratSubmissionRequest
        {
            Name = $"Valid submission URL {Guid.NewGuid()}",
            VideoUrl = videoUrl,
            MapId = 1,
            Side = "Attack"
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, submissionResponse.StatusCode);
    }

    [Fact]
    public async Task PatchWithoutUrl_KeepsPartialUpdateWorking()
    {
        using var content = new StringContent("""{"description":"URL omitted"}""", Encoding.UTF8, "application/json");
        var response = await Client.PatchAsync("/api/strats/1", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task AssertVideoUrlBadRequest(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.Equal("VideoUrl must be an absolute HTTP or HTTPS URL", result?.Error);
    }
}
