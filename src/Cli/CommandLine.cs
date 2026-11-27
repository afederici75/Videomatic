using System.CommandLine;
using Videomatic.Cli.Videos;

namespace Videomatic.Cli;

/// <summary>What the person can type, and how each command ends.</summary>
public sealed class CommandLine(TextWriter output, TextWriter error, SignInStore signIns)
{
    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly TextWriter _error = error ?? throw new ArgumentNullException(nameof(error));
    private readonly SignInStore _signIns = signIns ?? throw new ArgumentNullException(nameof(signIns));

    public async Task<int> Run(string[] arguments)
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
        var appAddress = new Argument<string>("app address") { Description = "Where the app listens." };
        var login = new Command("login", "Sign in, once per machine.") { appAddress };
        login.SetAction((parsed, cancellationToken) =>
            Succeed(new LoginRunner(_output, _signIns).Run(parsed.GetRequiredValue(appAddress), cancellationToken)));

        var videos = new VideoActions(_output, _error, _signIns);
        var videoAddress = new Argument<string>("address") { Description = "The video's YouTube ID or address." };
        var add = new Command("add", "Add a video.") { videoAddress };
        add.SetAction((parsed, cancellationToken) =>
            videos.Add(parsed.GetRequiredValue(videoAddress), cancellationToken));

        var list = new Command("list", "Every video and its state.");
        list.SetAction((_, cancellationToken) => videos.List(cancellationToken));

        return new RootCommand("One person's library of videos and their transcripts.") { login, add, list };
    }

    private static async Task<int> Succeed(Task command)
    {
        await command;
        return ExitCode.Success;
    }
}
