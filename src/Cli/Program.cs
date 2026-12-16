using Videomatic.Cli;

return await new CommandLine(Console.Out, Console.Error, AppSettings.Configure()).RunAsync(args);
