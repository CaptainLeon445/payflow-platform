using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;

using Wallet.Api.Common.Persistence;
using Wallet.Api.Common.Infrastructure;
using Wallet.Api.Common.Exceptions;
using Wallet.Api.Common.Models;
using Wallet.Api.Features.Wallets.Interfaces;
using Wallet.Api.Features.Wallets.Services;

var builder = WebApplication.CreateBuilder(args);
var baseConnectionString = builder.Configuration.GetConnectionString("WalletDatabase");
var connectionStringBuilder = new NpgsqlConnectionStringBuilder(baseConnectionString)
{
  Password = builder.Configuration["WalletDatabase:Password"]
};
builder.Services.AddDbContextPool<WalletDbContext>(opt => 
    opt.UseNpgsql(connectionStringBuilder.ConnectionString));

// Add services to the container.
builder.Services.AddHealthChecks()
.AddDbContextCheck<WalletDbContext>(
    name:"wallet-db",
    tags:["ready"]
);

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddControllers();
builder.Services.AddScoped<IWalletService, WalletService>();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var correlationId = context.HttpContext.Items[CorrelationIdMiddleware.HeaderName]?.ToString();

        var errors = context.ModelState
            .Where(x => x.Value?.Errors.Count > 0)
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value!.Errors.Select(e => e.ErrorMessage).ToArray());

        var payload = ApiResponse<object>.Fail(
            Code: "VALIDATION_ERROR",
            Message: "One or more validation errors occurred.",
            Details: errors,
            CorrelationId: correlationId);

        return new BadRequestObjectResult(payload);
    };
});

builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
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

