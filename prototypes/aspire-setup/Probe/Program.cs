// PROTOTYPE - throwaway. Stands in for the API to check what the setup can do.
using System.Diagnostics;
using Microsoft.Extensions.Options;
using Npgsql;

if (args is ["bench", var audio, var runtime, var models, .. var rest])
{
    var result = await Transcription.RunAsync(audio, runtime, models,
        rest.Length > 0 ? int.Parse(rest[0]) : 0, rest.Length > 1 ? rest[1] : null);
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(result));
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var configFolder = builder.Configuration["VIDEOMATIC_CONFIG"] ?? "/config";
var configFile = Path.Combine(configFolder, "appsettings.json");
Directory.CreateDirectory(configFolder);
if (!File.Exists(configFile))
    File.WriteAllText(configFile, """{ "Videomatic": { "ModelServer": "http://host.containers.internal:1234", "Greeting": "default" } }""");

// Environment variables are added again so that they stay above the file.
builder.Configuration.AddJsonFile(configFile, optional: false, reloadOnChange: true).AddEnvironmentVariables();
builder.Services.Configure<Settings>(builder.Configuration.GetSection("Videomatic"));

var app = builder.Build();
app.MapDefaultEndpoints();
var changes = 0;
app.Services.GetRequiredService<IOptionsMonitor<Settings>>().OnChange(_ => Interlocked.Increment(ref changes));

app.MapGet("/", () => new
{
    user = Environment.UserName,
    os = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
    runtime = Environment.Version.ToString(),
    inContainer = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"),
    vault = app.Configuration["VIDEOMATIC_VAULT"],
    media = app.Configuration["VIDEOMATIC_MEDIA"]
});

app.MapGet("/config", (IOptionsMonitor<Settings> options) => new
{
    options.CurrentValue.Greeting,
    options.CurrentValue.ModelServer,
    changes,
    fromEnvironment = Environment.GetEnvironmentVariables().Keys.Cast<string>().Where(k => k.StartsWith("Videomatic__", StringComparison.OrdinalIgnoreCase)),
    pollingWatcher = Environment.GetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER")
});

app.MapPost("/write/{name}", async (string name, IConfiguration config) =>
{
    foreach (var folder in new[] { config["VIDEOMATIC_VAULT"]!, config["VIDEOMATIC_MEDIA"]! })
        await File.WriteAllTextAsync(Path.Combine(folder, $"{name}.md"), $"# {name}\nWritten by the API at {DateTimeOffset.UtcNow:O}\n");
    return Results.Ok();
});

app.MapGet("/db", async (IConfiguration config, ILogger<Program> logger) =>
{
    await using var db = new NpgsqlConnection(config.GetConnectionString("videomatic"));
    await db.OpenAsync();
    await using var command = new NpgsqlCommand("""
        create table if not exists visit(at timestamptz not null default now());
        insert into visit default values;
        select count(*), current_setting('server_version') from visit;
        """, db);
    await using var reader = await command.ExecuteReaderAsync();
    await reader.ReadAsync();
    logger.LogInformation("PROTOTYPE database visit {Count}", reader.GetInt64(0));
    return new { visits = reader.GetInt64(0), server = reader.GetString(1) };
});

app.MapGet("/model-server", async (IOptionsMonitor<Settings> options) =>
{
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    var url = options.CurrentValue.ModelServer.TrimEnd('/');
    var models = await http.GetStringAsync($"{url}/v1/models");
    return Results.Text(models, "application/json");
});

app.MapPost("/transcribe", (string file, string runtime, IConfiguration config) =>
    Transcription.RunAsync(Path.Combine(config["VIDEOMATIC_MEDIA"]!, file), runtime, Path.Combine(config["VIDEOMATIC_MEDIA"]!, "models")));

app.Run();

sealed class Settings
{
    public string Greeting { get; set; } = "";
    public string ModelServer { get; set; } = "";
}
