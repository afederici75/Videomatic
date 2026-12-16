namespace Videomatic.Tests.Support;

/// <summary>A test of the command line against a running app.</summary>
public abstract class CommandLineTest(PostgresContainer postgres) : ApiTest(postgres)
{
    protected const int Success = 0;
    protected const int Error = 2;

    protected CommandLineProcess Videomatic { get; } = new();

    /// <summary>Sets the command line's settings to this test's app and its Access token.</summary>
    protected void PointAtApp()
    {
        Videomatic.Address = App.Address.ToString();
        Videomatic.Token = AccessToken;
    }
}
