namespace Videomatic.Tests.Support;

/// <summary>A test of the command line against a running app.</summary>
public abstract class CommandLineTest(PostgresContainer postgres) : ApiTest(postgres)
{
    protected const int Success = 0;
    protected const int ImportFailed = 1;
    protected const int Error = 2;

    protected CommandLineProcess Videomatic { get; } = new();

    protected async Task SignIn()
    {
        var run = await Videomatic.Run(["login", App.Address.ToString()], AccessToken);
        Assert.Equal(Success, run.ExitCode);
    }

    public override async ValueTask DisposeAsync()
    {
        Videomatic.Dispose();
        await base.DisposeAsync();
    }
}
