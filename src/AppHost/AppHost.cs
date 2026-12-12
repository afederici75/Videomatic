// Starts what the app needs in development: its database and the dashboard. The app itself runs
// directly on this computer, so it can be debugged.

const string DatabaseServer = "postgres";
const string DatabaseName = "videomatic";
// How the dashboard lists the database, so that it is not taken for the app.
const string DatabaseResourceName = "videomatic-db";
const string DatabaseVolume = "videomatic-postgres";
const string ApiName = "api";
const string ApiProject = "../Api/Api.csproj";
const string EnvironmentVariable = "ASPNETCORE_ENVIRONMENT";
const string EnvironmentName = "Development";
const string HealthPath = "/health";
const string WorkerName = "worker";
const string WorkerProject = "../Worker/Worker.csproj";
const int ApiPort = 5080;

var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddPostgres(DatabaseServer)
    .WithDataVolume(DatabaseVolume)
    .AddDatabase(DatabaseResourceName, DatabaseName);

builder.AddDotnetProject(ApiName, ApiProject)
    .WithHttpEndpoint(port: ApiPort)
    .WithEnvironment(EnvironmentVariable, EnvironmentName)
    .WithHttpHealthCheck(HealthPath)
    // The app still looks for its connection under the database's own name.
    .WithReference(database, connectionName: DatabaseName)
    .WaitFor(database);

// Runs what happens in the background, in a process of its own so that slow work cannot take the Api down.
builder.AddDotnetProject(WorkerName, WorkerProject)
    .WithEnvironment(EnvironmentVariable, EnvironmentName)
    .WithReference(database, connectionName: DatabaseName)
    .WaitFor(database);

builder.Build().Run();
