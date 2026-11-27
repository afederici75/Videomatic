using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Videomatic.ServiceDefaults;

/// <summary>What every service of an Install reports to the dashboard.</summary>
public static class ServiceDefaultsExtensions
{
    private const string HealthPath = "/health";
    private const string ExporterEndpointSetting = "OTEL_EXPORTER_OTLP_ENDPOINT";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        var telemetry = builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics.AddAspNetCoreInstrumentation().AddRuntimeInstrumentation())
            .WithTracing(tracing => tracing
                // A step under an untraced request must not be traced either. The development tools
                // ask for every step to be kept, which would leave a read's database work behind.
                .SetSampler(new ParentBasedSampler(new AlwaysOnSampler()))
                // Reads are asked for about once a second and would bury everything else.
                .AddAspNetCoreInstrumentation(options =>
                    options.Filter = context => !HttpMethods.IsGet(context.Request.Method)));

        if (!string.IsNullOrWhiteSpace(builder.Configuration[ExporterEndpointSetting]))
        {
            telemetry.UseOtlpExporter();
        }

        builder.Services.AddHealthChecks();
        return builder;
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapHealthChecks(HealthPath).AllowAnonymous();
        }

        return app;
    }
}
