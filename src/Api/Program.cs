using Videomatic.Api;
using Videomatic.Api.Videos;
using Videomatic.Application;
using Videomatic.Infrastructure;
using Videomatic.ServiceDefaults;
using Videomatic.SharedKernel;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddApi();
builder.Services.AddApplication();
builder.Services.AddInfrastructure();
// Here the saved events are published, their handlers run, and the old published ones are removed.
builder.Services.AddOutboxPublisher();
// Here the Jobs run too.
builder.Services.AddJobWorker();

var app = builder.Build();

app.UseApi();
app.MapDefaultEndpoints();
app.MapVideoEndpoints();

await app.RunAsync();
