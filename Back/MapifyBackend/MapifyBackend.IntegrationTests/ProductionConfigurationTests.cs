using Xunit;

namespace MapifyBackend.IntegrationTests;

public class ProductionConfigurationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("mapify-dev-admin-key")]
    [InlineData("too-short-for-production")]
    public async Task Production_InvalidAdminKey_FailsStartup(string? adminKey)
    {
        using var factory = new CustomWebApplicationFactory(
            adminApiKey: adminKey,
            environment: "Production");

        var exception = await Record.ExceptionAsync(async () =>
        {
            using var client = factory.CreateClient();
            await client.GetAsync("/api/strats");
        });

        Assert.NotNull(exception);
        Assert.Contains("admin API key", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Production_StrongAdminKey_StartsWithoutDemoData()
    {
        using var factory = new CustomWebApplicationFactory(
            includeDemo: false,
            adminApiKey: "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            environment: "Production");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/strats");

        response.EnsureSuccessStatusCode();
    }
}
