namespace Wallet.Tests;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Wallet.Api.Common.Persistence;

/// <summary>
/// Runs the real HTTP pipeline against an isolated in-memory database.
/// The in-memory provider does not enforce unique indexes or check constraints, and ignores transactions.
/// </summary>
public sealed class WalletApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"wallet-tests-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            // Drop the Npgsql configuration, otherwise EF sees two providers
            services.RemoveAll<IDbContextOptionsConfiguration<WalletDbContext>>();
            services.RemoveAll<DbContextOptions<WalletDbContext>>();
            services.AddDbContext<WalletDbContext>(options => options
                .UseInMemoryDatabase(_databaseName)
                // Deposits open a transaction, which this provider would otherwise reject
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        // Applies HasData, which seeds the system funding accounts
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<WalletDbContext>().Database.EnsureCreated();

        return host;
    }
}
