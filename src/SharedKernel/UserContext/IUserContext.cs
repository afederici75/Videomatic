using System.Security.Claims;

namespace Videomatic.SharedKernel.UserContext;

/// <summary>Who is asking, as standard claims, wherever the request came from.</summary>
public interface IUserContext
{
    public const string UnknownName = "UNKNOWN";

    ClaimsPrincipal User { get; }

    string Name => User.Identity?.Name ?? UnknownName;
}
