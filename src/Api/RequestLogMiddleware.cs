using System.Diagnostics;
using Videomatic.ServiceDefaults;

namespace Videomatic.Api;

/// <summary>
/// Says in one line what was asked for and how it was answered. Health checks are left out, as the
/// development tools ask for them over and over.
/// </summary>
internal sealed partial class RequestLogMiddleware(RequestDelegate next, ILogger<RequestLogMiddleware> logger)
{
    private readonly RequestDelegate _next = next ?? throw new ArgumentNullException(nameof(next));
    private readonly ILogger<RequestLogMiddleware> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments(ServiceDefaultsExtensions.HealthPath))
        {
            await _next(context);
            return;
        }

        var started = Stopwatch.GetTimestamp();
        await _next(context);
        LogAnswered(
            _logger, context.Request.Method, context.Request.Path, context.Response.StatusCode,
            (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    // The path only: what follows a question mark may hold what was sent.
    [LoggerMessage(LogLevel.Information, "{Method} {Path} responded {StatusCode} in {Milliseconds} ms")]
    private static partial void LogAnswered(
        ILogger logger, string method, PathString path, int statusCode, long milliseconds);
}
