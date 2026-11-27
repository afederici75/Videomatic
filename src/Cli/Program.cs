using Videomatic.Cli;

return await new CommandLine(Console.Out, Console.Error, SignInStore.Default()).Run(args);
