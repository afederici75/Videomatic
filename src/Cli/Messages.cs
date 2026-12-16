namespace Videomatic.Cli;

/// <summary>What the command line tells the person.</summary>
public static class Messages
{
    public const string NotSet =
        "Set Videomatic:Address and Videomatic:Token, in appsettings.json, in user secrets or in the environment.";
    public const string TokenRefused = "The app refused the token. Check Videomatic:Token.";
    public const string NotAnAppAddress = "Videomatic:Address must start with http:// or https://";

    public static string CannotReach(Uri address) => $"Cannot reach the app at {Shown(address)}";

    public static string NotTheApp(Uri address) => $"What answers at {Shown(address)} is not Videomatic.";

    public static string UnexpectedAnswer(Uri address, int status) =>
        $"The app at {Shown(address)} answered with an error ({status}).";

    public static string Shown(Uri address) => address.AbsoluteUri.TrimEnd('/');
}
