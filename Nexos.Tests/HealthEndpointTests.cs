using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Data.Sqlite;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Tests;

public sealed class HealthEndpointTests(NexosApiFactory factory)
    : IClassFixture<NexosApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GetHealth_ReturnsSuccessfulResponse()
    {
        HttpResponseMessage response = await _client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        HealthResponse? body = await response.Content.ReadFromJsonAsync<HealthResponse>();
        Assert.Equal("Healthy", body?.Status);
    }

    [Fact]
    public async Task GetRoot_ServesStaticIndexPage()
    {
        HttpResponseMessage response = await _client.GetAsync("/");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<title>Nexos | Organização compartilhada</title>", body);
        Assert.Contains("id=\"app-shell\"", body);
    }

    [Fact]
    public async Task FrontendAssets_CentralizeFetchCallsInApiModule()
    {
        HttpResponseMessage apiResponse = await _client.GetAsync("/js/api.js");
        HttpResponseMessage appResponse = await _client.GetAsync("/js/app.js");
        HttpResponseMessage cssResponse = await _client.GetAsync("/css/app.css");
        string apiScript = await apiResponse.Content.ReadAsStringAsync();
        string appScript = await appResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, apiResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, appResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, cssResponse.StatusCode);
        Assert.Contains("fetch(path, options)", apiScript);
        Assert.DoesNotContain("fetch(", appScript, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetSwaggerDocument_ReturnsOpenApiJson()
    {
        HttpResponseMessage response = await _client.GetAsync("/swagger/v1/swagger.json");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"openapi\"", body);
    }

    private sealed record HealthResponse(string Status);
}

public sealed class NexosApiFactory : WebApplicationFactory<Program>
{
    private static readonly string TestJwtKey =
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private readonly SqliteConnection _databaseConnection = new("Data Source=:memory:");

    public NexosApiFactory()
    {
        _databaseConnection.Open();
        Environment.SetEnvironmentVariable(
            "NEXOS_CONNECTION_STRING",
            "Host=localhost;Database=nexos_tests;Username=nexos;Password=nexos");
        Environment.SetEnvironmentVariable("NEXOS_JWT_KEY", TestJwtKey);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<NexosDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<NexosDbContext>>();
            services.RemoveAll<NexosDbContext>();
            services.AddDbContext<NexosDbContext>(options =>
                options.UseSqlite(_databaseConnection));
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        IHost host = base.CreateHost(builder);

        using IServiceScope scope = host.Services.CreateScope();
        NexosDbContext dbContext = scope.ServiceProvider.GetRequiredService<NexosDbContext>();
        dbContext.Database.EnsureCreated();

        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _databaseConnection.Dispose();
        }
    }
}
