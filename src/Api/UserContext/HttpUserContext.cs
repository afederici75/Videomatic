using System.Security.Claims;

namespace Videomatic.Api.UserContext;

/// <summary>Who sent the request being answered, or which background work is acting.</summary>
internal sealed class HttpUserContext(IHttpContextAccessor accessor, BackgroundUser background) : IUserContext
{
    private readonly IHttpContextAccessor _accessor = accessor ?? throw new ArgumentNullException(nameof(accessor));
    private readonly BackgroundUser _background = background ?? throw new ArgumentNullException(nameof(background));

    public ClaimsPrincipal User => _accessor.HttpContext?.User ?? _background.User;
}
