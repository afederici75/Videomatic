// PROTOTYPE - throwaway.
#pragma warning disable ASPIRECONTAINERRUNTIME001
var builder = DistributedApplication.CreateBuilder(args);

builder.AddDockerComposeEnvironment("compose")
    .WithDashboard(dashboard => dashboard
        // Aspire.Hosting.Docker 17.0.0 points at the nightly image unless told otherwise.
        .WithImage("mcr.microsoft.com/aspire/dashboard", "17.0")
        .WithHostPort(18888));

var password = builder.AddParameter("db-password", secret: true);
var postgres = builder.AddPostgres("postgres", password: password)
    .WithDataVolume("videomatic-proto-pg")
    .WithHostPort(15432)
    // Aspire creates the database in development only; in Compose the image has to.
    .WithEnvironment("POSTGRES_DB", "videomatic")
    .PublishAsDockerComposeService((_, service) =>
    {
        // Compose publishes no database port by itself.
        service.Ports = ["127.0.0.1:15432:5432"];
        service.Restart = "unless-stopped";
    });
var db = postgres.AddDatabase("videomatic");

// Scratch folders only; the real vault is never mounted here.
var run = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "run"));
var vault = Directory.CreateDirectory(Path.Combine(run, "vault")).FullName;
var config = Directory.CreateDirectory(Path.Combine(run, "config")).FullName;
var greeting = builder.Configuration["Probe:Greeting"];
// Off unless asked for, because a GPU run can take the desktop down with it.
var gpu = builder.Configuration["Probe:Gpu"] == "true";

// "--Probe:Api=project" runs the API on the host, as one would while debugging.
if (builder.Configuration["Probe:Api"] == "project")
{
    var project = builder.AddDotnetProject("api", "../Probe/Probe.csproj", options => options.ExcludeLaunchProfile = true)
        .WithHttpEndpoint(port: 18080)
        .WithReference(db).WaitFor(db)
        .WithEnvironment("VIDEOMATIC_VAULT", vault)
        .WithEnvironment("VIDEOMATIC_CONFIG", config)
        .WithEnvironment("VIDEOMATIC_MEDIA", Directory.CreateDirectory(Path.Combine(run, "media")).FullName);
    if (greeting is not null) project.WithEnvironment("Videomatic__Greeting", greeting);
}
else
{
    var api = builder.AddDockerfile("api", "..", "Probe/Dockerfile")
        .WithContainerRuntimeArgs("--security-opt", "label=disable")
        .WithHttpEndpoint(port: 18080, targetPort: 8080)
        .WithHttpHealthCheck("/health")
        .WithOtlpExporter()
        .WithReference(db).WaitFor(db)
        .WithBindMount(vault, "/vault")
        .WithBindMount(config, "/config")
        .WithVolume("videomatic-proto-media", "/media")
        .WithEnvironment("ASPNETCORE_HTTP_PORTS", "8080")
        .WithEnvironment("VIDEOMATIC_VAULT", "/vault")
        .WithEnvironment("VIDEOMATIC_CONFIG", "/config")
        .WithEnvironment("VIDEOMATIC_MEDIA", "/media")
        .PublishAsDockerComposeService((_, service) =>
        {
            service.SecurityOpt = ["label=disable"];
            if (gpu) service.Devices = ["nvidia.com/gpu=all"];
            service.Restart = "unless-stopped";
        });
    if (greeting is not null) api.WithEnvironment("Videomatic__Greeting", greeting);
    if (gpu) api.WithContainerRuntimeArgs("--device", "nvidia.com/gpu=all");

    // HTTPS in front of the API, in the generated Compose files only. The API itself is not published there.
    if (builder.ExecutionContext.IsPublishMode)
    {
        builder.AddDockerfile("caddy", "../Caddy")
            .WithHttpsEndpoint(port: 18443, targetPort: 443)
            .WithExternalHttpEndpoints()
            .WithVolume("videomatic-proto-caddy", "/data")
            .WaitFor(api)
            .PublishAsDockerComposeService((_, service) => service.Restart = "unless-stopped");
    }
}

builder.Build().Run();
