// Starts what the app needs in development: its database and the dashboard. The app itself runs
// directly on this computer, so it can be debugged.

const string DatabaseName = "videomatic";
const string DatabaseVolume = "videomatic-postgres";
const string ApiProject = "../Api/Api.csproj";
const string HealthPath = "/health";
const int ApiPort = 5080;

var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddPostgres("postgres")
    .WithDataVolume(DatabaseVolume)
    .AddDatabase(DatabaseName);

builder.AddDotnetProject("api", ApiProject)
    .WithHttpEndpoint(port: ApiPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithHttpHealthCheck(HealthPath)
    .WithReference(database)
    .WaitFor(database);

builder.Build().Run();
