namespace Wallet.Tests;

using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wallet.Api.Common.Persistence;

public class HealthAndCorrelationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HealthAndCorrelationTests(WebApplicationFactory<Program> factory)
    {
        // Point to an unreachable port with a 1-second timeout so readiness tests fail fast in CI
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:WalletDb"] = "Host=127.0.0.1;Port=59999;Database=wallet_test;Username=postgres;Password=test;Timeout=1;Command Timeout=1"
                });
            });
        });
    }

    [Fact]
    public async Task GetHealthLive_Returns200_AndGeneratesCorrelationId()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("X-Correlation-Id", out var values));
        Assert.False(string.IsNullOrWhiteSpace(values.Single()));
    }

    [Fact]
    public async Task GetHealthLive_EchoesProvidedCorrelationId()
    {
        var client = _factory.CreateClient();
        const string expectedId = "req-test-12345";
        client.DefaultRequestHeaders.Add("X-Correlation-Id", expectedId);

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expectedId, response.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact]
    public async Task GetHealthReady_WhenDatabaseUnreachable_Returns503()
    {
        // Prove the override is in use, so a 503 can't come from the default connection string
        using var scope = _factory.Services.CreateScope();
        var connectionString = scope.ServiceProvider.GetRequiredService<WalletDBContext>().Database.GetConnectionString();
        Assert.Contains("Port=59999", connectionString);

        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}
