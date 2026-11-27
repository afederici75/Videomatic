namespace Videomatic.Api;

/// <summary>
/// Records the requests turned away before any command saw them, such as one that cannot be read.
/// They are not crashes, and the framework would otherwise say nothing of use about them.
/// </summary>
internal sealed partial class RejectedRequestMiddleware(
    RequestDelegate next, ILogger<RejectedRequestMiddleware> logger)
{
    private readonly RequestDelegate _next = next ?? throw new ArgumentNullException(nameof(next));
    private readonly ILogger<RejectedRequestMiddleware> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (BadHttpRequestException rejected) when (!context.Response.HasStarted)
        {
            // The exception stays out of the log, because it can quote what was sent.
            context.Response.StatusCode = rejected.StatusCode;
            LogRejected(_logger, context.Request.Method, context.Request.Path, rejected.StatusCode);
            return;
        }

        // Routing answers these itself.
        if (context.Response.StatusCode is StatusCodes.Status404NotFound
            or StatusCodes.Status405MethodNotAllowed
            or StatusCodes.Status415UnsupportedMediaType)
        {
            LogRejected(_logger, context.Request.Method, context.Request.Path, context.Response.StatusCode);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Rejected {Method} {Path} with status {StatusCode}")]
    private static partial void LogRejected(ILogger logger, string method, PathString path, int statusCode);
}
