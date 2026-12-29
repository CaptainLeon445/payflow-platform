namespace Wallet.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wallet.Api.Common.Model.Enums;
using Wallet.Api.Common.Persistence;

public sealed class WalletEndpointsTests : IDisposable
{
    private const string WalletsUrl = "/api/wallet";

    // xUnit creates a new instance per test, so each test gets its own database
    private readonly WalletApiFactory _factory = new();
    private readonly HttpClient _client;

    public WalletEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task CreateWallet_WithValidRequest_Returns201_AndWalletCanBeFetched()
    {
        var response = await CreateWalletAsync("owner-1", "NGN");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await ReadJsonAsync(response)).GetProperty("data");
        Assert.NotEqual(Guid.Empty, created.GetProperty("id").GetGuid());
        Assert.Equal("owner-1", created.GetProperty("ownerId").GetString());
        Assert.Equal("NGN", created.GetProperty("currency").GetString());
        Assert.Equal(0, created.GetProperty("balance").GetInt64());
        Assert.NotEqual(default, created.GetProperty("createdAt").GetDateTime());

        Assert.NotNull(response.Headers.Location);
        var fetchedResponse = await _client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, fetchedResponse.StatusCode);
        var fetched = (await ReadJsonAsync(fetchedResponse)).GetProperty("data");
        Assert.Equal(created.GetProperty("id").GetGuid(), fetched.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task CreateWallet_WithInvalidCurrency_Returns400_AndDoesNotCreateWallet()
    {
        var response = await CreateWalletAsync("owner-1", "EUR");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorCodeAsync("VALIDATION_ERROR", response);
        Assert.Equal(0, await CountWalletsAsync());
    }

    [Fact]
    public async Task CreateWallet_WhenOwnerAlreadyHasCurrency_Returns409_AndKeepsOneWallet()
    {
        var first = await CreateWalletAsync("owner-1", "NGN");
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var duplicate = await CreateWalletAsync("owner-1", "NGN");

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        await AssertErrorCodeAsync("DUPLICATE_WALLET", duplicate);
        Assert.Equal(1, await CountWalletsAsync());
    }

    [Fact]
    public async Task GetWallet_WhenWalletDoesNotExist_Returns404()
    {
        var response = await _client.GetAsync($"{WalletsUrl}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorCodeAsync("NOT_FOUND", response);
    }

    private Task<HttpResponseMessage> CreateWalletAsync(string ownerId, string currency) =>
        _client.PostAsJsonAsync(WalletsUrl, new { ownerId, currency });

    private static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task AssertErrorCodeAsync(string expected, HttpResponseMessage response)
    {
        var body = await ReadJsonAsync(response);
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Equal(expected, body.GetProperty("error").GetProperty("code").GetString());
    }

    private async Task<int> CountWalletsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<WalletDbContext>().Wallet
            .CountAsync(w => w.AccountType == WalletAccountType.UserWallet);
    }
}
