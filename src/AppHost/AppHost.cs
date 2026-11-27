// Starts what the app needs in development: its database and the dashboard. The app itself runs
// directly on this computer, so it can be debugged.

const string DatabaseServer = "postgres";
const string DatabaseName = "videomatic";
const string DatabaseVolume = "videomatic-postgres";
const string ApiName = "api";
const string ApiProject = "../Api/Api.csproj";
const string EnvironmentVariable = "ASPNETCORE_ENVIRONMENT";
const string EnvironmentName = "Development";
const string HealthPath = "/health";
const int ApiPort = 5080;

var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddPostgres(DatabaseServer)
    .WithDataVolume(DatabaseVolume)
    .AddDatabase(DatabaseName);

builder.AddDotnetProject(ApiName, ApiProject)
    .WithHttpEndpoint(port: ApiPort)
    .WithEnvironment(EnvironmentVariable, EnvironmentName)
    .WithHttpHealthCheck(HealthPath)
    .WithReference(database)
    .WaitFor(database);

builder.Build().Run();
