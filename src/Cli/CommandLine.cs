using System.CommandLine;
using Microsoft.Extensions.Options;
using Videomatic.Cli.Videos;

namespace Videomatic.Cli;

/// <summary>What the person can type, and how each command ends.</summary>
public sealed class CommandLine(TextWriter output, TextWriter error, IOptions<VideomaticOptions> options)
{
    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly TextWriter _error = error ?? throw new ArgumentNullException(nameof(error));
    private readonly IOptions<VideomaticOptions> _options = options ?? throw new ArgumentNullException(nameof(options));

    public async Task<int> RunAsync(string[] arguments)
    {
        var parsed = Build().Parse(arguments);
        var configuration = new InvocationConfiguration
        {
            Output = _output,
            Error = _error,
            EnableDefaultExceptionHandler = false,
        };

        try
        {
            var exitCode = await parsed.InvokeAsync(configuration);
            // The library has said what is wrong, but ends with a code that means something else here.
            return parsed.Errors.Count > 0 ? ExitCode.Error : exitCode;
        }
        catch (OptionsValidationException failure)
        {
            await _error.WriteLineAsync(failure.Message);
            return ExitCode.Error;
        }
        catch (CommandFailedException failure)
        {
            await _error.WriteLineAsync(failure.Message);
            return ExitCode.Error;
        }
        catch (OperationCanceledException)
        {
            return ExitCode.Error;
        }
        catch (Exception exception)
        {
            await _error.WriteLineAsync(exception.ToString());
            return ExitCode.Error;
        }
    }

    private RootCommand Build()
    {
        var actions = new VideoActions(_output, _options);
        var videoAddress = new Argument<string>("address") { Description = "The video's YouTube ID or address." };
        var submit = new Command("submit", "Submit a video.") { videoAddress };
        submit.SetAction((parsed, cancellationToken) =>
            actions.SubmitAsync(parsed.GetRequiredValue(videoAddress), cancellationToken));

        var list = new Command("list", "Every video and its state.");
        list.SetAction((_, cancellationToken) => actions.ListAsync(cancellationToken));

        var videoId = new Argument<int>("id") { Description = "The video's ID, as the list shows it." };
        var get = new Command("get", "One video and its state.") { videoId };
        get.SetAction((parsed, cancellationToken) =>
            actions.GetAsync(parsed.GetRequiredValue(videoId), cancellationToken));

        var videos = new Command("videos", "The library's videos.") { submit, list, get };
        return new RootCommand("One person's library of videos and their transcripts.") { videos };
    }
}
