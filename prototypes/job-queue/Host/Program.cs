// PROTOTYPE: throwaway. Usage: Host <reset|submit|retry|redeliver|show|work|http>
using System.Diagnostics;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Proto.Application;
using Proto.Domain;
using Proto.Host;

var verb = args.FirstOrDefault() ?? "work";
if (verb == "http") { await HttpCheck.Run(); return; }

var database = Environment.GetEnvironmentVariable("DB") ?? "queue";
var outDir = Environment.GetEnvironmentVariable("OUT") ?? "out";
Directory.CreateDirectory(outDir);

var builder = Host.CreateApplicationBuilder();
builder.Logging.ClearProviders().AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "HH:mm:ss.f "; });
builder.Logging.SetMinimumLevel(LogLevel.Information)
    .AddFilter("Microsoft", LogLevel.Warning).AddFilter("Npgsql", LogLevel.Warning)
    .AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None);

var source = new NpgsqlDataSourceBuilder(
    $"Host=127.0.0.1;Port=55433;Username=postgres;Password=prototype;Database={database}");
// Opening a connection makes its own span, which the command filters do not cover.
source.ConfigureTracing(t => t.ConfigureCommandFilter(_ => !Quiet.IsOn).ConfigureBatchFilter(_ => !Quiet.IsOn)
    .EnablePhysicalOpenTracing(false));
var dataSource = source.Build();

builder.Services.AddSingleton(new Settings { Notes = Path.Combine(outDir, "notes") });
builder.Services.AddSingleton<OutboxSignal>();
builder.Services.AddDbContext<Db>(o => o.UseNpgsql(dataSource));
builder.Services.AddScoped<IStore, Store>();
builder.Services.AddScoped<IFakeWork, FakeWork>();
builder.Services.AddMediator(o =>
{
    o.ServiceLifetime = ServiceLifetime.Scoped; // handlers share the job's database context
    o.NotificationPublisherType = typeof(WrappingPublisher);
    o.PipelineBehaviors = [typeof(LoggingBehavior<,>)];
});
builder.Services.AddOpenTelemetry().WithTracing(t =>
{
    t.AddSource("Proto").AddNpgsql().AddProcessor(new SimpleActivityExportProcessor(new FileExporter(Path.Combine(outDir, "spans.tsv"))));
    if (Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT") is not null) t.AddOtlpExporter();
});
if (verb == "work")
{
    builder.Services.AddSingleton<IHostedService, OutboxDelivery>();
    foreach (var lane in Enum.GetValues<Lane>())
        builder.Services.AddSingleton<IHostedService>(sp => ActivatorUtilities.CreateInstance<LaneWorker>(sp, lane));
}

using var host = builder.Build();
if (verb == "work") { await host.RunAsync(); return; }

await host.StartAsync();
await using (var scope = host.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<Db>();
    var options = args.Skip(2).Select(a => a.Split('=')).ToDictionary(a => a[0], a => a.ElementAtOrDefault(1) ?? "1");
    int Option(string name, int fallback) => options.TryGetValue(name, out var v) ? int.Parse(v) : fallback;
    switch (verb)
    {
        case "reset":
            using (Quiet.On()) { await db.Database.EnsureDeletedAsync(); await db.Database.EnsureCreatedAsync(); }
            break;
        case "submit":
            using (var span = Proto.Host.Trace.Source.StartActivity($"submit {args[1]}"))
            {
                if (await db.Videos.AnyAsync(v => v.ProviderId == args[1])) { Console.WriteLine($"{args[1]} already submitted, nothing changed"); break; }
                db.Videos.Add(Video.Submit(args[1], Option("download", 5), Option("transcribe", 5), Option("fail", 0),
                    Option("permanent", 0) == 1, Option("blocking", 0) == 1));
                await db.SaveChangesAsync();
                Console.WriteLine($"{args[1]} submitted, trace {span?.TraceId}");
            }
            break;
        case "retry":
            using (var span = Proto.Host.Trace.Source.StartActivity($"retry {args[1]}"))
            {
                (await db.Videos.SingleAsync(v => v.ProviderId == args[1])).Retry();
                await db.SaveChangesAsync();
                Console.WriteLine($"{args[1]} retried, trace {span?.TraceId}");
            }
            break;
        case "redeliver":
            using (Quiet.On())
                Console.WriteLine($"marked {await db.Outbox.ExecuteUpdateAsync(u => u.SetProperty(o => o.DeliveredAt, (DateTimeOffset?)null))} events as undelivered");
            break;
        case "show": using (Quiet.On()) await Report.Show(db); break;
    }
}
await host.StopAsync();

sealed class FileExporter(string path) : BaseExporter<Activity>
{
    public override ExportResult Export(in Batch<Activity> batch)
    {
        foreach (var a in batch)
            File.AppendAllText(path, string.Join('\t', a.TraceId, a.ParentSpanId.ToString() == "0000000000000000" ? "root" : "child",
                a.Source.Name, a.DisplayName.ReplaceLineEndings(" "), string.Join(',', a.Links.Select(l => l.Context.TraceId))) + "\n");
        return ExportResult.Success;
    }
}
