using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Videomatic.Cli;

// What appsettings.json next to the program says, then user secrets, then environment variables such as
// Videomatic__Token, each overriding the one before.
var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddUserSecrets<VideomaticOptions>(optional: true)
    .AddEnvironmentVariables()
    .Build();

var services = new ServiceCollection();
services.AddOptions<VideomaticOptions>()
    .Bind(configuration.GetSection(VideomaticOptions.SectionName))
    .Validate(options => options.IsSet, Messages.NotSet)
    .Validate(options => !options.IsSet || options.HasWebAddress, Messages.NotAnAppAddress);

using var provider = services.BuildServiceProvider();
return await new CommandLine(Console.Out, Console.Error, provider.GetRequiredService<IOptions<VideomaticOptions>>())
    .RunAsync(args);
