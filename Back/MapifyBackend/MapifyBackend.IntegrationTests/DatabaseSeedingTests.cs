using System.Net;
using Dapper;
using MapifyBackend.database_files;
using MapifyBackend.Utility.Api;
using MapifyBackend.Utility.DTOs;
using Microsoft.Data.Sqlite;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class DatabaseSeedingTests : IDisposable
{
    private readonly string _dbFilePath = Path.Combine(Path.GetTempPath(), $"mapify_seed_{Guid.NewGuid()}.db");
    private string ConnectionString => $"Data Source={_dbFilePath}";

    [Fact]
    public async Task CleanDemoDatabase_ContainsReferenceAndDemoData()
    {
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: true);

        Assert.Equal(23, await Count("maps"));
        Assert.Equal(8, await Count("operators"));
        Assert.Equal(16, await Count("categories"));
        Assert.Equal(115, await Count("bombsites"));
        Assert.Equal(10, await Count("strats"));
        Assert.Equal(6, await Count("pending_strat_submissions"));
        Assert.Equal(16, await Count("strat_categories"));
        Assert.Equal(10, await Count("strat_operators"));
        Assert.Equal(6, await Count("pending_strat_submission_categories"));
        Assert.Equal(6, await Count("pending_strat_submission_operators"));
    }

    [Fact]
    public async Task CleanReferenceOnlyDatabase_ContainsNoDemoContent()
    {
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal(23, await Count("maps"));
        Assert.Equal(8, await Count("operators"));
        Assert.Equal(16, await Count("categories"));
        Assert.Equal(115, await Count("bombsites"));
        Assert.Equal(0, await Count("strats"));
        Assert.Equal(0, await Count("pending_strat_submissions"));
    }

    [Fact]
    public async Task RepeatedInitialization_DoesNotCreateDuplicates()
    {
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: true);
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: true);

        Assert.Equal(23, await Count("maps"));
        Assert.Equal(8, await Count("operators"));
        Assert.Equal(16, await Count("categories"));
        Assert.Equal(115, await Count("bombsites"));
        Assert.Equal(10, await Count("strats"));
        Assert.Equal(6, await Count("pending_strat_submissions"));
        Assert.Equal(16, await Count("strat_categories"));
        Assert.Equal(10, await Count("strat_operators"));
    }

    [Fact]
    public async Task ChangingIncludeDemo_PreservesExistingUserData()
    {
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);
        await using (var db = new SqliteConnection(ConnectionString))
        {
            await db.ExecuteAsync(
                "INSERT INTO strats(id, name, video_url, map_id, side) VALUES (100, 'User strat', 'https://example.com/user', 1, 'Attack')");
            await db.ExecuteAsync(
                "INSERT INTO pending_strat_submissions(id, name, video_url, map_id, side) VALUES (100, 'User submission', 'https://example.com/pending', 1, 'Attack')");
        }

        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: true);
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal(11, await Count("strats"));
        Assert.Equal(7, await Count("pending_strat_submissions"));
        Assert.Equal("User strat", await Scalar<string>("SELECT name FROM strats WHERE id = 100"));
        Assert.Equal("User submission", await Scalar<string>("SELECT name FROM pending_strat_submissions WHERE id = 100"));
    }

    [Fact]
    public async Task UserDataWithFormerDemoIds_IsNeverReplacedOrDeleted()
    {
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);
        await using (var db = new SqliteConnection(ConnectionString))
        {
            await db.ExecuteAsync(
                "INSERT INTO strats(id, name, video_url, map_id, side) VALUES (1, 'User strat at demo id', 'https://example.com/user', 1, 'Attack')");
            await db.ExecuteAsync(
                "INSERT INTO pending_strat_submissions(id, name, video_url, map_id, side) VALUES (1, 'User submission at demo id', 'https://example.com/pending', 1, 'Attack')");
        }

        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: true);
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal("User strat at demo id", await Scalar<string>("SELECT name FROM strats WHERE id = 1"));
        Assert.Equal("User submission at demo id", await Scalar<string>("SELECT name FROM pending_strat_submissions WHERE id = 1"));
        Assert.Equal(0, await Scalar<int>("SELECT COUNT(*) FROM strat_categories WHERE strat_id = 1"));
        Assert.Equal(0, await Scalar<int>("SELECT COUNT(*) FROM strat_operators WHERE strat_id = 1"));
        Assert.Equal(0, await Scalar<int>("SELECT COUNT(*) FROM pending_strat_submission_categories WHERE submission_id = 1"));
        Assert.Equal(0, await Scalar<int>("SELECT COUNT(*) FROM pending_strat_submission_operators WHERE submission_id = 1"));
    }

    [Fact]
    public async Task ReferenceEndpoint_WorksWithoutDemoData()
    {
        using var factory = new CustomWebApplicationFactory(includeDemo: false);
        using var client = factory.CreateClient();

        var referenceResponse = await client.GetAsync("/api/reference");
        var reference = await referenceResponse.ReadApiResponseAsync<ReferenceData>();
        var stratsResponse = await client.GetAsync("/api/strats");
        var strats = await stratsResponse.ReadApiResponseAsync<List<Strat>>();

        Assert.Equal(HttpStatusCode.OK, referenceResponse.StatusCode);
        Assert.NotEmpty(reference?.Data?.Maps ?? []);
        Assert.NotEmpty(reference?.Data?.Categories ?? []);
        Assert.NotEmpty(reference?.Data?.Operators ?? []);
        Assert.Empty(strats?.Data ?? []);
    }

    [Fact]
    public async Task TestFactory_ExplicitlyProvidesDemoFixtures()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyAuthMiddleware.HeaderName, CustomWebApplicationFactory.TestAdminKey);

        var strat = await (await client.GetAsync("/api/strats/1")).ReadApiResponseAsync<StratDetail>();
        var pending = await (await client.GetAsync("/api/submissions/admin/strats"))
            .ReadApiResponseAsync<List<StratSubmission>>();

        Assert.Equal("Cool Ash Rush", strat?.Data?.Name);
        Assert.Equal(6, pending?.Data?.Count);
    }

    private async Task<int> Count(string table)
    {
        await using var db = new SqliteConnection(ConnectionString);
        return await db.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM {table}");
    }

    private async Task<T> Scalar<T>(string sql)
    {
        await using var db = new SqliteConnection(ConnectionString);
        return (await db.ExecuteScalarAsync<T>(sql))!;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbFilePath)) File.Delete(_dbFilePath);
    }
}
