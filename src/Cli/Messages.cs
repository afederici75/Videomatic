namespace Videomatic.Cli;

/// <summary>What the command line tells the person.</summary>
public static class Messages
{
    public const string NotSignedIn = "Not signed in. Run: videomatic login <app address>";
    public const string SavedTokenRefused = "The app refused the saved token. Run: videomatic login <app address>";
    public const string TokenRefused = "The app refused that token.";
    public const string NotAnAppAddress = "The address must start with http:// or https://";
    public const string NoVideos = "No videos yet. Add one: videomatic add <address>";

    public const string NoteWritten = "Note written. This version stops here.";
    public const string StoppedWatching = "Stopped watching. The Import carries on.";
    public const string VideoGone = "The app no longer has this video.";

    public static string SignedIn(Uri address) => $"Signed in to {Shown(address)}.";

    public static string Failed(string id) => $"Failed. Add it again to start over: videomatic add {id}";

    public static string StillTrying(string trouble) => $"{trouble}. Still trying.";

    public static string CannotReach(Uri address) => $"Cannot reach the app at {Shown(address)}";

    public static string NotTheApp(Uri address) => $"What answers at {Shown(address)} is not Videomatic.";

    public static string UnexpectedAnswer(Uri address, int status) =>
        $"The app at {Shown(address)} answered with an error ({status}).";

    public static string Shown(Uri address) => address.AbsoluteUri.TrimEnd('/');
}
