using Scalar.AspNetCore;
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

var app = builder.Build();

app.UseApi();
app.MapDefaultEndpoints();
app.MapVideoEndpoints();
if (app.Environment.IsDevelopment())
{
    // The description, and the page that shows it, which anyone may read.
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

await app.RunAsync();
