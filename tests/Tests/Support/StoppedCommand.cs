using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Support;

/// <summary>A command for putting a behavior through its paces on its own.</summary>
public sealed record StoppedCommand : ICommand<Ardalis.Result.Result>;
