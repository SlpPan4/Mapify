using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dapper;
using MapifyBackend.database_files;
using MapifyBackend.Sketches;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using Microsoft.Data.Sqlite;
using SkiaSharp;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class SketchWorkflowTests : ControllerTestsBase
{
    [Fact]
    public async Task SubmissionApprovalAndPublicDetail_PreserveCompleteSketch()
    {
        MediaAsset icon = await UploadOperatorIcon();
        SketchDocument sketch = ValidSketch();
        sketch.Elements =
        [
            new OperatorSketchElement
            {
                Id = "01JOPERATOR0001",
                OperatorId = 1,
                AssetId = icon.Id,
                Role = SketchOperatorRole.Enemy,
                X = 840.5,
                Y = 650.25,
                Scale = 1.5,
                Rotation = -45
            },
            new OperatorSketchElement
            {
                Id = "operator-placeholder",
                OperatorId = 1,
                AssetId = null,
                Role = SketchOperatorRole.Neutral,
                X = 100,
                Y = 120
            },
            new NoteSketchElement
            {
                Id = "01JNOTE00000001",
                X = 1120,
                Y = 430,
                Text = "Rush through balcony"
            }
        ];

        var submit = await Client.PostAsJsonAsync("/api/submissions/strats", Submission(sketch));
        Assert.True(submit.StatusCode == HttpStatusCode.Created, await submit.Content.ReadAsStringAsync());
        int submissionId = await ReadId(submit, "submissionId");

        StratSubmission pending = (await (await Client.GetAsync(
            $"/api/submissions/admin/strats/{submissionId}")).ReadApiResponseAsync<StratSubmission>())!.Data!;
        AssertSketch(pending.Sketch, icon.Id);

        var approve = await Client.PostAsync($"/api/submissions/admin/strats/{submissionId}/approve", null);
        approve.EnsureSuccessStatusCode();
        int stratId = await ReadId(approve, "stratId");
        StratDetail detail = (await (await Client.GetAsync(
            $"/api/strats/{stratId}")).ReadApiResponseAsync<StratDetail>())!.Data!;
        AssertSketch(detail.Sketch, icon.Id);
        Assert.Equal([5], detail.Operators.Select(op => op.Id));

        await using var db = new SqliteConnection($"Data Source={Factory.DatabasePath}");
        string stored = await db.QuerySingleAsync<string>(
            "SELECT sketch_json FROM strats WHERE id = @stratId", new { stratId });
        using JsonDocument raw = JsonDocument.Parse(stored);
        Assert.Equal(JsonValueKind.Object, raw.RootElement.ValueKind);
        Assert.Equal("01JOPERATOR0001", raw.RootElement.GetProperty("elements")[0].GetProperty("id").GetString());
        Assert.Equal("enemy", raw.RootElement.GetProperty("elements")[0].GetProperty("role").GetString());

        var layoutUpload = await Client.PostAsync("/api/admin/maps/3/layout",
            MediaAssetTests.ImageForm(
                MediaAssetTests.Image(1280, 840, SKEncodedImageFormat.Png), "bank-v2.png"));
        Assert.Equal(HttpStatusCode.Created, layoutUpload.StatusCode);
        StratDetail afterLayoutChange = (await (await Client.GetAsync(
            $"/api/strats/{stratId}")).ReadApiResponseAsync<StratDetail>())!.Data!;
        Assert.Equal(1, afterLayoutChange.Sketch!.LayoutId);
        ReferenceData reference = (await (await Client.GetAsync(
            "/api/reference")).ReadApiResponseAsync<ReferenceData>())!.Data!;
        Assert.Equal(2, reference.Maps.Single(map => map.Id == 3).ActiveLayout!.Version);
    }

    [Fact]
    public async Task PendingAndPublishedSketches_CanBeReplacedAndCleared()
    {
        UploadedLayout pendingLayout = await UploadLayout(4);
        UploadedLayout publishedLayout = await UploadLayout(7);
        SketchDocument pendingSketch = ValidSketch();
        pendingSketch.LayoutId = pendingLayout.Layout.Id;
        SketchDocument publishedSketch = ValidSketch();
        publishedSketch.LayoutId = publishedLayout.Layout.Id;

        var pendingUpdate = await Client.PutAsJsonAsync("/api/submissions/admin/strats/4/sketch",
            new SketchUpdateRequest { Sketch = pendingSketch });
        Assert.True(pendingUpdate.StatusCode == HttpStatusCode.OK, await pendingUpdate.Content.ReadAsStringAsync());
        StratSubmission pending = (await (await Client.GetAsync(
            "/api/submissions/admin/strats/4")).ReadApiResponseAsync<StratSubmission>())!.Data!;
        Assert.Equal(pendingLayout.Layout.Id, pending.Sketch!.LayoutId);

        var publishedUpdate = await Client.PutAsJsonAsync("/api/strats/1/sketch",
            new SketchUpdateRequest { Sketch = publishedSketch });
        Assert.Equal(HttpStatusCode.OK, publishedUpdate.StatusCode);
        StratDetail published = (await (await Client.GetAsync(
            "/api/strats/1")).ReadApiResponseAsync<StratDetail>())!.Data!;
        Assert.Equal(publishedLayout.Layout.Id, published.Sketch!.LayoutId);

        Assert.Equal(HttpStatusCode.OK, (await Client.PutAsJsonAsync(
            "/api/submissions/admin/strats/4/sketch", new SketchUpdateRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.PutAsJsonAsync(
            "/api/strats/1/sketch", new SketchUpdateRequest())).StatusCode);
        pending = (await (await Client.GetAsync(
            "/api/submissions/admin/strats/4")).ReadApiResponseAsync<StratSubmission>())!.Data!;
        published = (await (await Client.GetAsync(
            "/api/strats/1")).ReadApiResponseAsync<StratDetail>())!.Data!;
        Assert.Null(pending.Sketch);
        Assert.Null(published.Sketch);
    }

    [Fact]
    public async Task LegacyStrategiesAndSubmissions_ReturnNullSketch()
    {
        StratDetail strat = (await (await Client.GetAsync(
            "/api/strats/1")).ReadApiResponseAsync<StratDetail>())!.Data!;
        StratSubmission pending = (await (await Client.GetAsync(
            "/api/submissions/admin/strats/4")).ReadApiResponseAsync<StratSubmission>())!.Data!;

        Assert.Null(strat.Sketch);
        Assert.Null(pending.Sketch);
    }

    [Theory]
    [InlineData(SketchInvalidCase.SchemaVersion)]
    [InlineData(SketchInvalidCase.DuplicateElementId)]
    [InlineData(SketchInvalidCase.EmptyElementId)]
    [InlineData(SketchInvalidCase.NegativeCoordinate)]
    [InlineData(SketchInvalidCase.CoordinateOutsideCanvas)]
    [InlineData(SketchInvalidCase.CanvasMismatch)]
    [InlineData(SketchInvalidCase.MissingLayout)]
    [InlineData(SketchInvalidCase.WrongMapLayout)]
    [InlineData(SketchInvalidCase.MissingOperator)]
    [InlineData(SketchInvalidCase.WrongAssetKind)]
    [InlineData(SketchInvalidCase.InvalidScale)]
    [InlineData(SketchInvalidCase.InvalidRotation)]
    [InlineData(SketchInvalidCase.NoteTooLong)]
    [InlineData(SketchInvalidCase.TooManyElements)]
    public async Task Submission_InvalidSketch_ReturnsBadRequest(SketchInvalidCase invalidCase)
    {
        SketchDocument sketch = await InvalidSketch(invalidCase);

        var response = await Client.PostAsJsonAsync("/api/submissions/strats", Submission(sketch));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public async Task Submission_UnknownSchemaVersion_ReturnsBadRequest(int version)
    {
        string json = $$"""
        {
          "name":"Sketch submission","videoUrl":"https://example.com","mapId":3,"side":"Defense",
          "categoryIds":[5],"operatorIds":[5],
          "sketch":{"schemaVersion":{{version}},"layoutId":1,"canvas":{"width":1280,"height":840},
            "elements":[{"id":"note","type":"note","x":0,"y":0,"text":"Note"}]}
        }
        """;

        var response = await Client.PostAsync("/api/submissions/strats",
            new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("arrow")]
    [InlineData("gadget")]
    [InlineData("visionCone")]
    public async Task Submission_UnsupportedElementType_ReturnsBadRequest(string type)
    {
        string json = $$"""
        {
          "name":"Sketch submission","videoUrl":"https://example.com","mapId":3,"side":"Defense",
          "categoryIds":[5],"operatorIds":[5],
          "sketch":{"schemaVersion":1,"layoutId":1,"canvas":{"width":1280,"height":840},
            "elements":[{"id":"future","type":"{{type}}","x":0,"y":0}]}
        }
        """;

        var response = await Client.PostAsync("/api/submissions/strats",
            new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Submission_NestedJsonStringInsteadOfSketchObject_ReturnsBadRequest()
    {
        string json = """
        {
          "name":"Sketch submission","videoUrl":"https://example.com","mapId":3,"side":"Defense",
          "categoryIds":[5],"operatorIds":[5],
          "sketch":"{\"schemaVersion\":1}"
        }
        """;

        var response = await Client.PostAsync("/api/submissions/strats",
            new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<SketchDocument> InvalidSketch(SketchInvalidCase invalidCase)
    {
        SketchDocument sketch = ValidSketch();
        switch (invalidCase)
        {
            case SketchInvalidCase.SchemaVersion:
                sketch.SchemaVersion = 99;
                break;
            case SketchInvalidCase.DuplicateElementId:
                sketch.Elements.Add(new NoteSketchElement { Id = "note", X = 1, Y = 1, Text = "Duplicate" });
                break;
            case SketchInvalidCase.EmptyElementId:
                sketch.Elements[0].Id = " ";
                break;
            case SketchInvalidCase.NegativeCoordinate:
                sketch.Elements[0].X = -1;
                break;
            case SketchInvalidCase.CoordinateOutsideCanvas:
                sketch.Elements[0].Y = 841;
                break;
            case SketchInvalidCase.CanvasMismatch:
                sketch.Canvas.Width = 4096;
                break;
            case SketchInvalidCase.MissingLayout:
                sketch.LayoutId = 99999;
                break;
            case SketchInvalidCase.WrongMapLayout:
                UploadedLayout oregon = await UploadLayout(1);
                sketch.LayoutId = oregon.Layout.Id;
                break;
            case SketchInvalidCase.MissingOperator:
                sketch.Elements = [new OperatorSketchElement
                {
                    Id = "missing", OperatorId = 99999, AssetId = 1, X = 1, Y = 1, Scale = 1
                }];
                break;
            case SketchInvalidCase.WrongAssetKind:
                sketch.Elements = [new OperatorSketchElement
                {
                    Id = "wrong-asset", OperatorId = 1, AssetId = 1, X = 1, Y = 1, Scale = 1
                }];
                break;
            case SketchInvalidCase.InvalidScale:
            case SketchInvalidCase.InvalidRotation:
                MediaAsset icon = await UploadOperatorIcon();
                sketch.Elements = [new OperatorSketchElement
                {
                    Id = "invalid-number", OperatorId = 1, AssetId = icon.Id, X = 1, Y = 1,
                    Scale = invalidCase == SketchInvalidCase.InvalidScale ? 0 : 1,
                    Rotation = invalidCase == SketchInvalidCase.InvalidRotation ? 361 : 0
                }];
                break;
            case SketchInvalidCase.NoteTooLong:
                ((NoteSketchElement)sketch.Elements[0]).Text = new string('x', 501);
                break;
            case SketchInvalidCase.TooManyElements:
                sketch.Elements = Enumerable.Range(0, 201).Select(index => (SketchElement)new NoteSketchElement
                {
                    Id = $"note-{index}", X = 0, Y = 0, Text = "Note"
                }).ToList();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(invalidCase));
        }
        return sketch;
    }

    private static SketchDocument ValidSketch() => new()
    {
        SchemaVersion = 1,
        LayoutId = 1,
        Canvas = new SketchCanvas { Width = 1280, Height = 840 },
        Elements = [new NoteSketchElement { Id = "note", X = 100, Y = 100, Text = "Plain text" }]
    };

    private static StratSubmissionRequest Submission(SketchDocument? sketch) => new()
    {
        Name = "Defense sketch",
        VideoUrl = "https://example.com",
        MapId = 3,
        Side = "Defense",
        CategoryIds = [5],
        OperatorIds = [5],
        Sketch = sketch
    };

    private async Task<MediaAsset> UploadOperatorIcon()
    {
        var response = await Client.PostAsync("/api/admin/operators/1/icon",
            MediaAssetTests.ImageForm(
                MediaAssetTests.Image(32, 32, SKEncodedImageFormat.Png), "operator.png"));
        response.EnsureSuccessStatusCode();
        return (await response.ReadApiResponseAsync<MediaAsset>())!.Data!;
    }

    private async Task<UploadedLayout> UploadLayout(int mapId)
    {
        var response = await Client.PostAsync($"/api/admin/maps/{mapId}/layout",
            MediaAssetTests.ImageForm(
                MediaAssetTests.Image(1280, 840, SKEncodedImageFormat.Png), $"map-{mapId}.png"));
        response.EnsureSuccessStatusCode();
        return (await response.ReadApiResponseAsync<UploadedLayout>())!.Data!;
    }

    private static async Task<int> ReadId(HttpResponseMessage response, string property)
    {
        using JsonDocument body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return body.RootElement.GetProperty("data").GetProperty(property).GetInt32();
    }

    private static void AssertSketch(SketchDocument? sketch, int assetId)
    {
        Assert.NotNull(sketch);
        Assert.Equal(1, sketch.SchemaVersion);
        Assert.Equal(1, sketch.LayoutId);
        Assert.Equal(1280, sketch.Canvas.Width);
        Assert.Equal(840, sketch.Canvas.Height);
        Assert.Equal(3, sketch.Elements.Count);
        OperatorSketchElement operatorElement = Assert.IsType<OperatorSketchElement>(sketch.Elements[0]);
        Assert.Equal("01JOPERATOR0001", operatorElement.Id);
        Assert.Equal(1, operatorElement.OperatorId);
        Assert.Equal(assetId, operatorElement.AssetId);
        Assert.Equal(SketchOperatorRole.Enemy, operatorElement.Role);
        Assert.Equal(840.5, operatorElement.X);
        Assert.Equal(650.25, operatorElement.Y);
        Assert.Equal(1.5, operatorElement.Scale);
        Assert.Equal(-45, operatorElement.Rotation);
        OperatorSketchElement placeholder = Assert.IsType<OperatorSketchElement>(sketch.Elements[1]);
        Assert.Equal("operator-placeholder", placeholder.Id);
        Assert.Null(placeholder.AssetId);
        Assert.Equal(SketchOperatorRole.Neutral, placeholder.Role);
        NoteSketchElement note = Assert.IsType<NoteSketchElement>(sketch.Elements[2]);
        Assert.Equal("01JNOTE00000001", note.Id);
        Assert.Equal(1120, note.X);
        Assert.Equal(430, note.Y);
        Assert.Equal("Rush through balcony", note.Text);
    }
}

public enum SketchInvalidCase
{
    SchemaVersion,
    DuplicateElementId,
    EmptyElementId,
    NegativeCoordinate,
    CoordinateOutsideCanvas,
    CanvasMismatch,
    MissingLayout,
    WrongMapLayout,
    MissingOperator,
    WrongAssetKind,
    InvalidScale,
    InvalidRotation,
    NoteTooLong,
    TooManyElements
}
