using System.Net;
using System.Text;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class ForwardedHeadersTests
{
    private static StringContent EmptyJson() => new("{}", Encoding.UTF8, "application/json");

    private static async Task<HttpResponseMessage> SubmitFrom(
        HttpClient client,
        string forwardedAddress,
        string forwardedProtocol = "https")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/submissions/strats")
        {
            Content = EmptyJson()
        };
        request.Headers.Add("X-Forwarded-For", forwardedAddress);
        request.Headers.Add("X-Forwarded-Proto", forwardedProtocol);
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task TrustedProxy_ForwardedClientAddressControlsRateLimit()
    {
        using var factory = new CustomWebApplicationFactory(
            submissionPermitLimit: 1,
            remoteIpAddress: "192.0.2.10",
            trustedProxy: "192.0.2.10");
        using var client = factory.CreateClient();

        using var first = await SubmitFrom(client, "198.51.100.10");
        using var sameClient = await SubmitFrom(client, "198.51.100.10");

        Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, sameClient.StatusCode);
    }

    [Fact]
    public async Task TrustedProxy_SeparateClientAddressesHaveIndependentRateLimits()
    {
        using var factory = new CustomWebApplicationFactory(
            submissionPermitLimit: 1,
            remoteIpAddress: "192.0.2.10",
            trustedProxy: "192.0.2.10");
        using var client = factory.CreateClient();

        using var firstClient = await SubmitFrom(client, "198.51.100.10");
        using var secondClient = await SubmitFrom(client, "198.51.100.20");
        using var firstClientAgain = await SubmitFrom(client, "198.51.100.10");

        Assert.NotEqual(HttpStatusCode.TooManyRequests, firstClient.StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, secondClient.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, firstClientAgain.StatusCode);
    }

    [Fact]
    public async Task TrustedProxy_ForwardedProtocolUpdatesRequestScheme()
    {
        using var factory = new CustomWebApplicationFactory(
            remoteIpAddress: "192.0.2.10",
            trustedProxy: "192.0.2.10",
            captureRequestProtocol: true);
        using var client = factory.CreateClient();

        using var response = await SubmitFrom(client, "198.51.100.10", "https");

        Assert.Equal("https", Assert.Single(response.Headers.GetValues("X-Test-Request-Protocol")));
    }

    [Fact]
    public async Task DirectUntrustedRequest_IgnoresForwardedProtocol()
    {
        using var factory = new CustomWebApplicationFactory(
            remoteIpAddress: "192.0.2.10",
            trustedProxy: "192.0.2.20",
            captureRequestProtocol: true);
        using var client = factory.CreateClient();

        using var response = await SubmitFrom(client, "198.51.100.10", "https");

        Assert.Equal("http", Assert.Single(response.Headers.GetValues("X-Test-Request-Protocol")));
    }

    [Fact]
    public async Task DirectUntrustedRequest_CannotBypassRateLimitWithForgedHeaders()
    {
        using var factory = new CustomWebApplicationFactory(
            submissionPermitLimit: 1,
            remoteIpAddress: "192.0.2.10",
            trustedProxy: "192.0.2.20");
        using var client = factory.CreateClient();

        using var first = await SubmitFrom(client, "198.51.100.10");
        using var forgedSecond = await SubmitFrom(client, "198.51.100.20");
        using var forgedThird = await SubmitFrom(client, "203.0.113.30");

        Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, forgedSecond.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, forgedThird.StatusCode);
    }
}
