using System.Net;
using System.Net.Http.Headers;
using Dapper;
using MapifyBackend.database_files;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using Microsoft.Data.Sqlite;
using SkiaSharp;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class MediaAssetTests : ControllerTestsBase
{
    [Fact]
    public async Task FreshDatabase_ImportsBankLayoutAndExposesReferenceMetadata()
    {
        ReferenceData reference = await GetReference();
        ReferenceMap bank = reference.Maps.Single(map => map.Name == "Bank");

        Assert.NotNull(bank.ActiveLayout);
        Assert.Equal(3, bank.ActiveLayout.MapId);
        Assert.Equal(1, bank.ActiveLayout.Version);
        Assert.Equal(1280, bank.ActiveLayout.Width);
        Assert.Equal(840, bank.ActiveLayout.Height);
        Assert.True(bank.ActiveLayout.IsActive);
        Assert.All(reference.Maps.Where(map => map.Id != bank.Id), map => Assert.Null(map.ActiveLayout));

        var content = await Client.GetAsync(bank.ActiveLayout.ContentUrl);
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        Assert.Equal("image/png", content.Content.Headers.ContentType?.MediaType);
        Assert.Equal(540681, (await content.Content.ReadAsByteArrayAsync()).Length);
    }

    [Fact]
    public async Task RepeatedDefaultImport_DoesNotDuplicateMetadataOrFiles()
    {
        Reinitialize();

        Assert.Equal(1, await Scalar<int>("SELECT COUNT(*) FROM media_assets"));
        Assert.Equal(1, await Scalar<int>("SELECT COUNT(*) FROM map_layouts"));
        Assert.Single(Directory.GetFiles(Factory.MediaRoot, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task DefaultImport_ExistingOrphanFile_ReconcilesMetadataWithoutOverwritingFile()
    {
        string defaultFile = Directory.GetFiles(Factory.MediaRoot, "*", SearchOption.AllDirectories).Single();
        DateTime lastWrite = File.GetLastWriteTimeUtc(defaultFile);
        SqliteConnection.ClearAllPools();
        File.Delete(Factory.DatabasePath);

        Reinitialize();

        Assert.Equal(lastWrite, File.GetLastWriteTimeUtc(defaultFile));
        Assert.Equal(1, await Scalar<int>("SELECT COUNT(*) FROM media_assets"));
        Assert.Equal(1, (await GetReference()).Maps.Single(map => map.Id == 3).ActiveLayout!.Version);
    }

    [Fact]
    public async Task UploadedLayout_BecomesActiveAndDefaultsDoNotReactivate()
    {
        MapLayout original = (await GetReference()).Maps.Single(map => map.Id == 3).ActiveLayout!;
        var upload = await Client.PostAsync("/api/admin/maps/3/layout",
            ImageForm(Image(1280, 840, SKEncodedImageFormat.Png), "replacement.png"));

        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        UploadedLayout uploaded = (await upload.ReadApiResponseAsync<UploadedLayout>())!.Data!;
        Assert.Equal(2, uploaded.Layout.Version);
        Assert.True(uploaded.Layout.IsActive);
        Assert.Equal("admin_upload", uploaded.Asset.Origin);
        Assert.Equal($"/api/assets/{uploaded.Asset.Id}/content", uploaded.Asset.ContentUrl);

        Reinitialize();
        ReferenceData reference = await GetReference();
        MapLayout active = reference.Maps.Single(map => map.Id == 3).ActiveLayout!;
        Assert.Equal(uploaded.Layout.Id, active.Id);
        Assert.Equal(2, active.Version);
        Assert.Equal(2, await Scalar<int>("SELECT COUNT(*) FROM map_layouts WHERE map_id = 3"));
        Assert.Equal(0, await Scalar<int>(
            "SELECT is_active FROM map_layouts WHERE id = @id", new { id = original.Id }));
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync(original.ContentUrl)).StatusCode);
    }

    [Fact]
    public async Task OperatorUploads_UpdateReferenceAndPreserveReplacedAssets()
    {
        var first = await Client.PostAsync("/api/admin/operators/1/icon",
            ImageForm(Image(24, 32, SKEncodedImageFormat.Png), "ash.png"));
        MediaAsset firstIcon = (await first.ReadApiResponseAsync<MediaAsset>())!.Data!;
        var second = await Client.PostAsync("/api/admin/operators/1/icon",
            ImageForm(Image(40, 48, SKEncodedImageFormat.Png), "ash-new.png"));
        MediaAsset secondIcon = (await second.ReadApiResponseAsync<MediaAsset>())!.Data!;
        var gadget = await Client.PostAsync("/api/admin/operators/1/gadget-icon",
            ImageForm(Image(16, 16, SKEncodedImageFormat.Png), "breach.png"));
        MediaAsset gadgetIcon = (await gadget.ReadApiResponseAsync<MediaAsset>())!.Data!;

        Reinitialize();
        Operator ash = (await GetReference()).Operators.Single(op => op.Id == 1);
        Assert.Equal(secondIcon.Id, ash.IconAssetId);
        Assert.Equal(secondIcon.ContentUrl, ash.IconUrl);
        Assert.Equal(gadgetIcon.Id, ash.GadgetAssetId);
        Assert.Equal(gadgetIcon.ContentUrl, ash.GadgetIconUrl);
        Assert.Equal("operator_icon", secondIcon.Kind);
        Assert.Equal("gadget_icon", gadgetIcon.Kind);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync(firstIcon.ContentUrl)).StatusCode);
        Assert.Equal(2, await Scalar<int>(
            "SELECT COUNT(*) FROM media_assets WHERE kind = 'operator_icon'"));
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png, "image/png")]
    [InlineData(SKEncodedImageFormat.Jpeg, "image/jpeg")]
    [InlineData(SKEncodedImageFormat.Webp, "image/webp")]
    public async Task Upload_DecodesSupportedRasterFormats(SKEncodedImageFormat format, string contentType)
    {
        var response = await Client.PostAsync("/api/admin/operators/1/icon",
            ImageForm(Image(20, 20, format), $"icon.{format.ToString().ToLowerInvariant()}"));

        response.EnsureSuccessStatusCode();
        MediaAsset asset = (await response.ReadApiResponseAsync<MediaAsset>())!.Data!;
        Assert.Equal(contentType, asset.ContentType);
        var content = await Client.GetAsync(asset.ContentUrl);
        Assert.Equal(contentType, content.Content.Headers.ContentType?.MediaType);
        Assert.Equal(asset.ByteSize, (await content.Content.ReadAsByteArrayAsync()).LongLength);
    }

    [Fact]
    public async Task PublicAssetContent_HasCachingHeadersAndDoesNotRequireAdminKey()
    {
        ReferenceData reference = await GetReference();
        string url = reference.Maps.Single(map => map.Id == 3).ActiveLayout!.ContentUrl;
        using var anonymous = Factory.CreateClient();

        var response = await anonymous.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public, max-age=31536000, immutable", response.Headers.CacheControl?.ToString());
        Assert.NotNull(response.Headers.ETag);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/assets/99999/content")).StatusCode);
    }

    [Theory]
    [InlineData("../outside.png")]
    [InlineData("..\\outside.png")]
    [InlineData("/tmp/outside.png")]
    public async Task Upload_TraversalLikeFilename_ReturnsBadRequest(string filename)
    {
        var response = await Client.PostAsync("/api/admin/operators/1/icon",
            ImageForm(Image(8, 8, SKEncodedImageFormat.Png), filename));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(Factory.MediaRoot)!, "outside.png")));
    }

    [Theory]
    [InlineData("not an image", "fake.png")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'></svg>", "icon.svg")]
    public async Task Upload_InvalidOrSvgContent_ReturnsBadRequest(string content, string filename)
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(content)), "file", filename);

        var response = await Client.PostAsync("/api/admin/operators/1/icon", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await GetReference()).Operators.Single(op => op.Id == 1).IconAssetId);
    }

    [Fact]
    public async Task UploadLayout_WrongCanvasDimensions_ReturnsBadRequest()
    {
        var response = await Client.PostAsync("/api/admin/maps/3/layout",
            ImageForm(Image(640, 480, SKEncodedImageFormat.Png), "wrong-size.png"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, (await GetReference()).Maps.Single(map => map.Id == 3).ActiveLayout!.Version);
    }

    [Fact]
    public async Task AdminUploads_RequireApiKey()
    {
        Client.DefaultRequestHeaders.Remove(ApiKeyAuthMiddleware.HeaderName);

        var response = await Client.PostAsync("/api/admin/operators/1/icon",
            ImageForm(Image(8, 8, SKEncodedImageFormat.Png), "icon.png"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<ReferenceData> GetReference()
        => (await (await Client.GetAsync("/api/reference")).ReadApiResponseAsync<ReferenceData>())!.Data!;

    private void Reinitialize()
        => DatabaseInitializer.EnsureDatabaseCreated(
            $"Data Source={Factory.DatabasePath}", includeDemo: false, Factory.MediaRoot);

    private async Task<T> Scalar<T>(string sql, object? parameters = null)
    {
        await using var db = new SqliteConnection($"Data Source={Factory.DatabasePath}");
        return (await db.ExecuteScalarAsync<T>(sql, parameters))!;
    }

    internal static byte[] Image(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.SteelBlue);
        using SKData data = bitmap.Encode(format, 90)
            ?? throw new InvalidOperationException("Test image encoding failed");
        return data.ToArray();
    }

    internal static MultipartFormDataContent ImageForm(byte[] bytes, string filename)
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(content, "file", filename);
        return form;
    }
}

public class MediaUploadLimitTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory = new(
        includeDemo: false, mediaMaxFileBytes: 100, mediaMaxWidth: 8, mediaMaxHeight: 8);
    private readonly HttpClient _client;

    public MediaUploadLimitTests()
    {
        _client = _factory.CreateClient();
        _client.DefaultRequestHeaders.Add(
            ApiKeyAuthMiddleware.HeaderName, CustomWebApplicationFactory.TestAdminKey);
    }

    [Fact]
    public async Task Upload_TooManyBytes_ReturnsBadRequest()
    {
        var response = await _client.PostAsync("/api/admin/operators/1/icon",
            MediaAssetTests.ImageForm(new byte[101], "large.png"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Upload_ExcessiveDimensions_ReturnsBadRequest()
    {
        var response = await _client.PostAsync("/api/admin/operators/1/icon",
            MediaAssetTests.ImageForm(
                MediaAssetTests.Image(9, 8, SKEncodedImageFormat.Png), "wide.png"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
