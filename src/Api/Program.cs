using System.Reflection;
using Scalar.AspNetCore;
using Videomatic.Api;
using Videomatic.Api.Videos;
using Videomatic.Application;
using Videomatic.Infrastructure;
using Videomatic.ServiceDefaults;
using Videomatic.SharedKernel;

var builder = WebApplication.CreateBuilder(args);

// The build runs this program to have its endpoints described, and then there is no token, Vault or database.
var describing = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

builder.AddServiceDefaults();
builder.AddApiDescription();
builder.Services.AddApplication();
if (!describing)
{
    builder.AddApi();
    builder.Services.AddInfrastructure();
}

var app = builder.Build();

if (!describing)
{
    app.UseApi();
}

app.MapDefaultEndpoints();
app.MapVideoEndpoints();
if (app.Environment.IsDevelopment())
{
    // The description, and the page that shows it, which anyone may read.
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

await app.RunAsync();
