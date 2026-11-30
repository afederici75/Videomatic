using System.Security.Claims;

namespace Videomatic.SharedKernel.UserContext;

/// <summary>The same user, whoever asks, for a program that serves no requests.</summary>
internal sealed class StaticUserContext(ClaimsPrincipal user) : IUserContext
{
    public ClaimsPrincipal User { get; } = user ?? throw new ArgumentNullException(nameof(user));
}
