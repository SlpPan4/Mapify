using MapifyBackend.database_files;
using MapifyBackend.Utility.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace MapifyBackend.IntegrationTests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string TestAdminKey = "test-admin-key";

    private readonly string _dbFilePath;
    private readonly bool _includeDemo;
    private readonly SubmissionRateLimitOptions _rateLimitOptions;
    private readonly long _mediaMaxFileBytes;
    private readonly int _mediaMaxWidth;
    private readonly int _mediaMaxHeight;
    private readonly string? _remoteIpAddress;
    private readonly string? _trustedProxy;
    private readonly string? _adminApiKey;
    private readonly string _environment;
    private readonly bool _captureRequestProtocol;

    public string DatabasePath => _dbFilePath;
    public string MediaRoot => $"{_dbFilePath}.media";

    public CustomWebApplicationFactory(
        int submissionPermitLimit = 1_000_000,
        int submissionWindowSeconds = 60,
        bool includeDemo = true,
        long mediaMaxFileBytes = 10 * 1024 * 1024,
        int mediaMaxWidth = 8192,
        int mediaMaxHeight = 8192,
        string? remoteIpAddress = null,
        string? trustedProxy = null,
        string? adminApiKey = TestAdminKey,
        string environment = "Development",
        bool captureRequestProtocol = false)
    {
        _dbFilePath = Path.Combine(Path.GetTempPath(), $"mapify_test_{Guid.NewGuid()}.db");
        _includeDemo = includeDemo;
        _remoteIpAddress = remoteIpAddress;
        _trustedProxy = trustedProxy;
        _adminApiKey = adminApiKey;
        _environment = environment;
        _captureRequestProtocol = captureRequestProtocol;
        _mediaMaxFileBytes = mediaMaxFileBytes;
        _mediaMaxWidth = mediaMaxWidth;
        _mediaMaxHeight = mediaMaxHeight;
        // The limit is effectively disabled by default so existing tests do not hit it
        // (all requests share one IP). Rate-limit tests pass their own values.
        _rateLimitOptions = new SubmissionRateLimitOptions
        {
            PermitLimit = submissionPermitLimit,
            WindowSeconds = submissionWindowSeconds
        };
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["AdminApi:Key"] = _adminApiKey,
                ["Seeding:IncludeDemo"] = _includeDemo ? "true" : "false",
                ["ConnectionStrings:Default"] = $"Data Source={_dbFilePath}",
                ["Media:Root"] = MediaRoot,
                ["Media:MaxFileBytes"] = _mediaMaxFileBytes.ToString(),
                ["Media:MaxWidth"] = _mediaMaxWidth.ToString(),
                ["Media:MaxHeight"] = _mediaMaxHeight.ToString()
            };
            if (_trustedProxy is not null)
                settings["ForwardedHeaders:KnownProxies:0"] = _trustedProxy;
            config.AddInMemoryCollection(settings);
        });

        builder.ConfigureServices(services =>
        {
            // Override rate limits for the test app instance (last registration wins).
            services.AddSingleton(_rateLimitOptions);
            if (_remoteIpAddress is not null)
                services.Insert(0, ServiceDescriptor.Singleton<IStartupFilter>(
                    new RemoteAddressStartupFilter(IPAddress.Parse(_remoteIpAddress))));
            if (_captureRequestProtocol)
                services.Insert(0, ServiceDescriptor.Singleton<IStartupFilter>(
                    new RequestProtocolStartupFilter()));
        });
    }

    private sealed class RemoteAddressStartupFilter(IPAddress remoteAddress) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextRequest) =>
            {
                context.Connection.RemoteIpAddress = remoteAddress;
                await nextRequest();
            });
            next(app);
        };
    }

    private sealed class RequestProtocolStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextRequest) =>
            {
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers["X-Test-Request-Protocol"] = context.Request.Scheme;
                    return Task.CompletedTask;
                });
                await nextRequest();
            });
            next(app);
        };
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        try
        {
            if (File.Exists(_dbFilePath))
                File.Delete(_dbFilePath);
            if (Directory.Exists(MediaRoot))
                Directory.Delete(MediaRoot, recursive: true);
        }
        catch
        {
            // best effort cleanup
        }
    }
}
