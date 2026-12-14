namespace Videomatic.Cli.Login;

/// <summary>Where the app is and the Access token it asks for.</summary>
public sealed record SignIn(Uri Address, string Token);
