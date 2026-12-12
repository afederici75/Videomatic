namespace Videomatic.Worker;

internal static class WorkerProgram
{
    // Not top-level statements, whose class would share its name with the Api's.
    private static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.AddWorker();

        await builder.Build().RunAsync();
    }
}
