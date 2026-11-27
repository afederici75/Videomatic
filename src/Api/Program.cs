using Videomatic.Api;
using Videomatic.Api.Videos;
using Videomatic.Application;
using Videomatic.Infrastructure;
using Videomatic.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddApi();
builder.Services.AddApplication();
builder.Services.AddInfrastructure();

var app = builder.Build();

app.UseApi();
app.MapDefaultEndpoints();
app.MapVideoEndpoints();

await app.RunAsync();
