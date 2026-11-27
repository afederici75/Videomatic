using System.Text.Json;

namespace Videomatic.Application.Jobs;

/// <summary>How a command is kept on a Job, and rebuilt from it to be sent.</summary>
public static class JobCommands
{
    private static readonly Dictionary<string, Type> Types = ApplicationAssembly.Instance.GetTypes()
        .Where(type => type is { IsAbstract: false, IsInterface: false } && type.IsAssignableTo(typeof(IJobCommand)))
        .ToDictionary(type => type.Name);

    public static Job NewJob(IJobCommand command, VideoId videoId, Lane lane, DateTime now) => Job.Create(
        videoId, command.GetType().Name, JsonSerializer.Serialize(command, command.GetType()), lane, now);

    /// <exception cref="InvalidOperationException">No command goes by the Job's name.</exception>
    public static IJobCommand Read(Job job)
    {
        var type = Types.GetValueOrDefault(job.Command)
            ?? throw new InvalidOperationException($"No command is called {job.Command}.");
        return (IJobCommand)JsonSerializer.Deserialize(job.Data, type)!;
    }
}
