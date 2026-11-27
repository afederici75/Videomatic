namespace Videomatic.Tests.Support;

public sealed record CommandLineRun(int ExitCode, string Output, string Error);
