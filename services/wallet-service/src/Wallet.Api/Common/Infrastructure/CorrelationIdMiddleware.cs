using Microsoft.Extensions.Primitives;

namespace Wallet.Api.Common.Infrastructure;

public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        // 1. Reuse incoming ID if present, otherwise generate one
        var correlationId = TryGetValidHeader(context.Request.Headers, out var incomingId)
            ? incomingId
            : Guid.NewGuid().ToString("N");

        // Make it easy for controllers/services to read if needed
        context.Items[HeaderName] = correlationId;

        // 2. Echo in response headers before headers are sent
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        // 3. Attach to structured log scope for the whole request
        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId
        });

        logger.LogInformation("Handling {Method} {Path}", context.Request.Method, context.Request.Path);

        await next(context);
    }

    private static bool TryGetValidHeader(IHeaderDictionary headers, out string value)
    {
        value = string.Empty;
        if (!headers.TryGetValue(HeaderName, out StringValues raw) || StringValues.IsNullOrEmpty(raw))
            return false;

        var candidate = raw.ToString().Trim();
        // Basic guard against header injection or absurdly long values
        if (candidate.Length is 0 or > 128 || candidate.Any(ch => ch is '\r' or '\n'))
            return false;

        value = candidate;
        return true;
    }
}
