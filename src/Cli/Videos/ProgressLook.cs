namespace Videomatic.Cli.Videos;

/// <summary>What the latest look at a watched Import found.</summary>
/// <param name="Video">How the Video was last seen; nothing before the first look.</param>
/// <param name="Notice">What stands between the command line and the app, if anything.</param>
/// <param name="Frame">How many looks there have been, which turns the spinner.</param>
internal sealed record ProgressLook(GetVideoResponse? Video, string? Notice, int Frame);
