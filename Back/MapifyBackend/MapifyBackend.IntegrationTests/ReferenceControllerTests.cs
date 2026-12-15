using System.Net;
using MapifyBackend.database_files;
using MapifyBackend.Utility.DTOs;
using MapifyBackend.Utility.Enums;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class ReferenceControllerTests : ControllerTestsBase
{
    [Fact]
    public async Task GetReference_WithoutApiKey_Returns200WithEnvelope()
    {
        var keyless = Factory.CreateClient();

        var response = await keyless.GetAsync("/api/reference");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.ReadApiResponseAsync<ReferenceData>();
        Assert.NotNull(result);
        Assert.Equal(200, result.Status);
        Assert.Null(result.Error);
        Assert.NotNull(result.Data);
    }

    [Fact]
    public async Task GetReference_ReturnsMapsWithTheirBombsites()
    {
        var response = await Client.GetAsync("/api/reference");

        var result = await response.ReadApiResponseAsync<ReferenceData>();
        var data = Assert.IsType<ReferenceData>(result?.Data);
        Assert.NotEmpty(data.Maps);

        var oregon = Assert.Single(data.Maps, m => m.Name == "Oregon");
        Assert.Equal(1, oregon.Id);
        Assert.Equal(5, oregon.Bombsites.Count);
        Assert.Contains(oregon.Bombsites, b => b.Name == "Site A");
        Assert.Contains(oregon.Bombsites, b => b.Name == "All");
        Assert.All(oregon.Bombsites, b => Assert.Equal(oregon.Id, b.MapId));
        Assert.All(data.Maps, m => Assert.NotNull(m.Bombsites));
    }

    [Fact]
    public async Task GetReference_SerializesCamelCaseAndSideStrings()
    {
        var response = await Client.GetAsync("/api/reference");

        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync();
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(200, root.GetProperty("status").GetInt32());

        var data = root.GetProperty("data");
        var map = data.GetProperty("maps")[0];
        Assert.True(map.TryGetProperty("id", out _));
        Assert.True(map.TryGetProperty("name", out _));
        var bombsite = map.GetProperty("bombsites")[0];
        Assert.True(bombsite.TryGetProperty("mapId", out _));
        Assert.True(data.GetProperty("categories")[0].TryGetProperty("side", out var categorySide));
        Assert.True(
            categorySide.GetString() is "Attack" or "Defense",
            "Side must be serialized as a string");
        Assert.True(data.GetProperty("operators")[0].TryGetProperty("side", out var operatorSide));
        Assert.True(operatorSide.GetString() is "Attack" or "Defense");
    }

    [Fact]
    public async Task GetReference_ReturnsCategoriesAndOperators()
    {
        var response = await Client.GetAsync("/api/reference");

        var result = await response.ReadApiResponseAsync<ReferenceData>();
        var data = Assert.IsType<ReferenceData>(result?.Data);

        Assert.NotEmpty(data.Categories);
        var rush = Assert.Single(data.Categories, c => c.Name == "Rush");
        Assert.Equal(Side.Attack, rush.Side);
        Assert.Contains(data.Categories, c => c.Side == Side.Defense);

        Assert.NotEmpty(data.Operators);
        var ash = Assert.Single(data.Operators, o => o.Name == "Ash");
        Assert.Equal(Side.Attack, ash.Side);
        Assert.Contains(data.Operators, o => o.Side == Side.Defense);
    }

    [Fact]
    public async Task GetReference_MatchesIndividualReferenceEndpoints()
    {
        var referenceResponse = await Client.GetAsync("/api/reference");
        var reference = (await referenceResponse.ReadApiResponseAsync<ReferenceData>())?.Data;
        Assert.NotNull(reference);

        var mapsResponse = await Client.GetAsync("/api/maps");
        var maps = (await mapsResponse.ReadApiResponseAsync<List<Map>>())?.Data;
        Assert.NotNull(maps);
        Assert.Equal(maps.Count, reference.Maps.Count);
        foreach (var map in maps)
        {
            var detailResponse = await Client.GetAsync($"/api/maps/{map.Id}");
            var detail = (await detailResponse.ReadApiResponseAsync<Map>())?.Data;
            Assert.NotNull(detail);

            var referenceMap = Assert.Single(reference.Maps, m => m.Id == map.Id);
            Assert.Equal(map.Name, referenceMap.Name);
            Assert.Equal(detail.Name, referenceMap.Name);
            Assert.Equal(
                detail.Bombsites.Select(b => (b.Id, b.MapId, b.Name)).OrderBy(b => b.Id),
                referenceMap.Bombsites.Select(b => (b.Id, b.MapId, b.Name)).OrderBy(b => b.Id));
        }

        var categoriesResponse = await Client.GetAsync("/api/categories");
        var categories = (await categoriesResponse.ReadApiResponseAsync<List<Category>>())?.Data;
        Assert.NotNull(categories);
        Assert.Equal(
            categories.Select(c => (c.Id, c.Name, c.Side)).OrderBy(c => c.Id),
            reference.Categories.Select(c => (c.Id, c.Name, c.Side)).OrderBy(c => c.Id));

        var operatorsResponse = await Client.GetAsync("/api/operators");
        var operators = (await operatorsResponse.ReadApiResponseAsync<List<Operator>>())?.Data;
        Assert.NotNull(operators);
        Assert.Equal(
            operators.Select(o => (o.Id, o.Name, o.Side)).OrderBy(o => o.Id),
            reference.Operators.Select(o => (o.Id, o.Name, o.Side)).OrderBy(o => o.Id));
    }
}
