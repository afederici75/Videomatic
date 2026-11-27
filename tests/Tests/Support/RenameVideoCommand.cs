using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Support;

/// <summary>A command that says which Video it is about, which none of the app's does yet.</summary>
public sealed record RenameVideoCommand(VideoId VideoId, string Title) : ICommand<Ardalis.Result.Result>;
