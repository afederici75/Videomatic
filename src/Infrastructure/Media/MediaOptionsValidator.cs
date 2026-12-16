namespace Videomatic.Infrastructure.Media;

/// <summary>What the settings must say, and what must be on disk, for the Worker to start.</summary>
internal sealed class MediaOptionsValidator : AbstractValidator<MediaOptions>
{
    public MediaOptionsValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(media => media.AudioPath)
            .NotEmpty()
            .WithMessage($"No folder for audio is configured. Set {MediaOptions.AudioPathKey} to the full path of "
                + "a folder, in appsettings.json, in user secrets or in the environment variable Media__AudioPath.")
            .Must(Path.IsPathFullyQualified)
            .WithMessage(media => $"{MediaOptions.AudioPathKey} must be a full path, and {media.AudioPath} is not.")
            // A folder that is not mounted must not be taken for one to fill.
            .Must(Directory.Exists)
            .WithMessage(media => $"The folder for audio, {media.AudioPath}, does not exist.");
    }
}
