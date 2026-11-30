using System.Security.Claims;
using Videomatic.SharedKernel.UserContext;

namespace Videomatic.Tests.Support;

/// <summary>Who is asking, for a behavior put through its paces on its own.</summary>
public sealed class NobodyInParticular : IUserContext
{
    public ClaimsPrincipal User { get; } = new();
}
