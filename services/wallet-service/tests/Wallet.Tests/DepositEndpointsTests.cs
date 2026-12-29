namespace Wallet.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wallet.Api.Common.Exceptions;
using Wallet.Api.Common.Model.Entities;
using Wallet.Api.Common.Model.Enums;
using Wallet.Api.Common.Persistence;

public sealed class DepositEndpointsTests : IDisposable
{
    private const string WalletsUrl = "/api/wallet";

    // xUnit creates a new instance per test, so each test gets its own database
    private readonly WalletApiFactory _factory = new();
    private readonly HttpClient _client;

    public DepositEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Deposit_IncreasesWalletBalance()
    {
        var walletId = await CreateWalletAsync("owner-1", "NGN");

        var first = await DepositAsync(walletId, 5_000, "dep-1");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(5_000, await ReadBalanceAsync(first));

        var second = await DepositAsync(walletId, 2_500, "dep-2");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(7_500, await ReadBalanceAsync(second));

        // Read back, so the assertion covers what was stored and not only the deposit response
        Assert.Equal(7_500, await ReadBalanceAsync(await _client.GetAsync($"{WalletsUrl}/{walletId}")));
    }

    [Fact]
    public async Task Deposit_WritesJournalEntryWhoseLinesSumToZero()
    {
        var walletId = await CreateWalletAsync("owner-1", "NGN");

        (await DepositAsync(walletId, 5_000, "dep-1")).EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        var entry = await db.JournalEntry.SingleAsync();
        Assert.Equal("dep-1", entry.Reference);
        Assert.Equal(JournalEntryType.Deposit, entry.Type);

        var lines = await db.LedgerLines.Where(l => l.JournalEntryId == entry.Id).ToListAsync();
        Assert.Equal(2, lines.Count);
        Assert.Equal(0, lines.Sum(l => l.EntryDirection == JournalEntryDirection.Credit ? l.Amount : -l.Amount));

        // The sum alone would also pass if the two sides were swapped
        var credit = Assert.Single(lines, l => l.EntryDirection == JournalEntryDirection.Credit);
        Assert.Equal(walletId, credit.WalletAccountId);
        Assert.Equal(5_000, credit.Amount);
        var debit = Assert.Single(lines, l => l.EntryDirection == JournalEntryDirection.Debit);
        Assert.Equal(WalletDbContext.SystemFundingAccountIdInNGN, debit.WalletAccountId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public async Task Deposit_WithInvalidAmount_Returns400_AndChangesNothing(long amount)
    {
        var walletId = await CreateWalletAsync("owner-1", "NGN");

        var response = await DepositAsync(walletId, amount, "dep-1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorCodeAsync("INVALID_AMOUNT", response);
        await AssertNoMoneyMovedAsync();
    }

    [Fact]
    public async Task Deposit_ToUnknownWallet_Returns404_AndChangesNothing()
    {
        var response = await DepositAsync(Guid.NewGuid(), 5_000, "dep-1");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorCodeAsync("NOT_FOUND", response);
        await AssertNoMoneyMovedAsync();
    }

    [Fact]
    public async Task Deposit_RepeatedWithSameReference_Returns200_AndDepositsOnce()
    {
        var walletId = await CreateWalletAsync("owner-1", "NGN");
        (await DepositAsync(walletId, 5_000, "dep-1")).EnsureSuccessStatusCode();

        var retry = await DepositAsync(walletId, 5_000, "dep-1");

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(5_000, await ReadBalanceAsync(retry));
        await AssertFundingMirrorsWalletsAsync(
            WalletDbContext.SystemFundingAccountIdInNGN, CurrencyISOCode.NGN, expectedWalletTotal: 5_000);
    }

    [Theory]
    [InlineData(true, 5_000)] // different wallet
    [InlineData(false, 7_000)] // different amount
    public async Task Deposit_ReusingReferenceForDifferentDeposit_Returns409_AndMovesNothing(
        bool useOtherWallet, long amount)
    {
        var walletId = await CreateWalletAsync("owner-1", "NGN");
        var otherWalletId = await CreateWalletAsync("owner-2", "NGN");
        (await DepositAsync(walletId, 5_000, "dep-1")).EnsureSuccessStatusCode();

        var response = await DepositAsync(useOtherWallet ? otherWalletId : walletId, amount, "dep-1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorCodeAsync("DUPLICATE_REFERENCE", response);
        await AssertFundingMirrorsWalletsAsync(
            WalletDbContext.SystemFundingAccountIdInNGN, CurrencyISOCode.NGN, expectedWalletTotal: 5_000);
    }

    [Fact]
    public async Task FundingAccountBalance_EqualsMinusTotalOfAllWallets_PerCurrency()
    {
        var ngn1 = await CreateWalletAsync("owner-1", "NGN");
        var ngn2 = await CreateWalletAsync("owner-2", "NGN");
        var usd = await CreateWalletAsync("owner-1", "USD");

        (await DepositAsync(ngn1, 5_000, "dep-1")).EnsureSuccessStatusCode();
        (await DepositAsync(ngn1, 1_250, "dep-2")).EnsureSuccessStatusCode();
        (await DepositAsync(ngn2, 3_000, "dep-3")).EnsureSuccessStatusCode();
        (await DepositAsync(usd, 700, "dep-4")).EnsureSuccessStatusCode();

        await AssertFundingMirrorsWalletsAsync(
            WalletDbContext.SystemFundingAccountIdInNGN, CurrencyISOCode.NGN, expectedWalletTotal: 9_250);
        await AssertFundingMirrorsWalletsAsync(
            WalletDbContext.SystemFundingAccountIdInUSD, CurrencyISOCode.USD, expectedWalletTotal: 700);
    }

    [Fact]
    public async Task SaveChangesAsync_WithUnbalancedJournalEntry_Throws()
    {
        var walletId = await CreateWalletAsync("owner-1", "NGN");
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        var entry = new JournalEntriesEntity { Type = JournalEntryType.Deposit, Reference = "unbalanced" };
        db.JournalEntry.Add(entry);
        db.LedgerLines.AddRange(
            new LedgerLinesEntity
            {
                WalletAccountId = walletId, JournalEntryId = entry.Id,
                EntryDirection = JournalEntryDirection.Credit, Amount = 5_000
            },
            new LedgerLinesEntity
            {
                WalletAccountId = WalletDbContext.SystemFundingAccountIdInNGN, JournalEntryId = entry.Id,
                EntryDirection = JournalEntryDirection.Debit, Amount = 4_999
            });

        await Assert.ThrowsAsync<UnbalancedJournalLedgerLinesEntryException>(() => db.SaveChangesAsync());
    }

    private async Task AssertFundingMirrorsWalletsAsync(
        Guid fundingAccountId, CurrencyISOCode currency, long expectedWalletTotal)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        var walletTotal = await db.Wallet
            .Where(w => w.AccountType == WalletAccountType.UserWallet && w.Currency == currency)
            .SumAsync(w => w.Balance);
        var funding = await db.Wallet.SingleAsync(w => w.Id == fundingAccountId);

        Assert.Equal(expectedWalletTotal, walletTotal);
        Assert.Equal(-walletTotal, funding.Balance);
    }

    private async Task AssertNoMoneyMovedAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        Assert.All(await db.Wallet.ToListAsync(), w => Assert.Equal(0, w.Balance));
        Assert.Empty(await db.JournalEntry.ToListAsync());
        Assert.Empty(await db.LedgerLines.ToListAsync());
    }

    private async Task<Guid> CreateWalletAsync(string ownerId, string currency)
    {
        var response = await _client.PostAsJsonAsync(WalletsUrl, new { ownerId, currency });
        response.EnsureSuccessStatusCode();
        return (await ReadJsonAsync(response)).GetProperty("data").GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> DepositAsync(Guid walletId, long amount, string reference) =>
        _client.PostAsJsonAsync($"{WalletsUrl}/{walletId}/deposits", new { reference, amount });

    private static async Task<long> ReadBalanceAsync(HttpResponseMessage response) =>
        (await ReadJsonAsync(response)).GetProperty("data").GetProperty("balance").GetInt64();

    private static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task AssertErrorCodeAsync(string expected, HttpResponseMessage response)
    {
        var body = await ReadJsonAsync(response);
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Equal(expected, body.GetProperty("error").GetProperty("code").GetString());
    }
}
