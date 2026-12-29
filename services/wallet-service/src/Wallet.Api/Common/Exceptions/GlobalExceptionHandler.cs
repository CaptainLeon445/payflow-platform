using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Wallet.Api.Common.Models;
using Wallet.Api.Common.Infrastructure;

namespace Wallet.Api.Common.Exceptions;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var correlationId = httpContext.Items[CorrelationIdMiddleware.HeaderName]?.ToString();

        var (statusCode, errorCode, message) = exception switch
        {
            DomainException domainEx => (domainEx.StatusCode, domainEx.ErrorCode, domainEx.Message),

            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "CONCURRENCY_CONFLICT",
                "The wallet was modified by another request. Please retry."),

            // PostgreSQL unique constraint violation (SQLSTATE 23505)
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => (
                StatusCodes.Status409Conflict,
                "DUPLICATE_RESOURCE",
                "A record with the same unique key already exists."),

            _ => (
                StatusCodes.Status500InternalServerError,
                "INTERNAL_ERROR",
                environment.IsDevelopment() ? exception.Message : "An unexpected error occurred.")
        };

        // Log expected domain/client errors at Warning, and unexpected failures at Error
        if (statusCode >= 500)
        {
            logger.LogError(
                exception,
                "Unhandled server error {ErrorCode} ({StatusCode}) on {Method} {Path}",
                errorCode, statusCode, httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning(
                "Request rejected with {ErrorCode} ({StatusCode}): {Message}",
                errorCode, statusCode, message);
        }

        httpContext.Response.StatusCode = statusCode;

        var payload = ApiResponse<object>.Fail(errorCode, message, CorrelationId: correlationId);
        await httpContext.Response.WriteAsJsonAsync(payload, cancellationToken);

        return true;
    }
}

