namespace Videomatic.Cli;

/// <summary>What the command line tells the person.</summary>
public static class Messages
{
    public const string NotSignedIn = "Not signed in. Run: videomatic login <app address>";
    public const string SavedTokenRefused = "The app refused the saved token. Run: videomatic login <app address>";
    public const string TokenRefused = "The app refused that token.";
    public const string NotAnAppAddress = "The address must start with http:// or https://";
    public const string NoVideos = "No videos yet. Add one: videomatic videos add <address>";

    public static string SignedIn(Uri address) => $"Signed in to {Shown(address)}.";

    public const string NoteWritten = "Note written. This version stops here.";
    public const string StoppedWatching = "Stopped watching. The import carries on.";

    public static string TryingAgain(string problem) => $"{problem}. Trying again.";

    public static string CannotReach(Uri address) => $"Cannot reach the app at {Shown(address)}";

    public static string NotTheApp(Uri address) => $"What answers at {Shown(address)} is not Videomatic.";

    public static string UnexpectedAnswer(Uri address, int status) =>
        $"The app at {Shown(address)} answered with an error ({status}).";

    public static string Shown(Uri address) => address.AbsoluteUri.TrimEnd('/');
}
