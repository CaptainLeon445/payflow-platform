using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;


using Wallet.Api.Common.Persistence;
using Wallet.Api.Common.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Read configuration when the context is resolved, so overrides added by WebApplicationFactory are seen
builder.Services.AddDbContextPool<WalletDBContext>((serviceProvider, options) =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var connectionString = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("WalletDb"));

    // Optional: lets local development keep only the password in user secrets
    var password = configuration["WalletDb:Password"];
    if (!string.IsNullOrEmpty(password))
    {
        connectionString.Password = password;
    }

    options.UseNpgsql(connectionString.ConnectionString);
});

// Add services to the container.
builder.Services.AddHealthChecks()
.AddDbContextCheck<WalletDBContext>(
    name:"wallet-db",
    tags:["ready"]
);

builder.Services.AddControllers();

builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseHttpsRedirection();

app.UseAuthorization();

// 200 OK while the process is up (runs no external dependency checks)
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});

// 200 OK only when WalletDbContext can connect to PostgreSQL, otherwise 503 Service Unavailable
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapControllers();

app.Run();


public partial class Program;

