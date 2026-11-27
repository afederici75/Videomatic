using Mediator;
using Npgsql;
using Videomatic.Api;
using Videomatic.Api.Authentication;
using Videomatic.Api.Videos;
using Videomatic.Infrastructure;
using Videomatic.ServiceDefaults;
using Videomatic.SharedKernel;
using Videomatic.SharedKernel.Telemetry;

var builder = WebApplication.CreateBuilder(args);
var configFolder = builder.Configuration.AddConfigFolder();

builder.AddServiceDefaults();
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource(OperationRecorder.SourceName).AddNpgsql())
    .WithMetrics(metrics => metrics.AddMeter(OperationRecorder.SourceName));

builder.Services.AddProblemDetails();
// Otherwise a request that cannot be read is turned away without a word.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddAccessTokenAuthentication(configFolder.ReadOrCreateAccessToken());
builder.Services.AddSharedKernel();
builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.PipelineBehaviors = [typeof(TelemetryBehavior<,>)];
});
builder.Services.AddInfrastructure();

var app = builder.Build();

app.UseExceptionHandler();
app.UseMiddleware<RejectedRequestMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.MapDefaultEndpoints();
app.MapVideoEndpoints();

await app.RunAsync();
