using System.Security.Claims;

namespace Videomatic.Api.UserContext;

/// <summary>Who sent the request being answered.</summary>
internal sealed class HttpUserContext(IHttpContextAccessor accessor) : IUserContext
{
    private readonly IHttpContextAccessor _accessor = accessor ?? throw new ArgumentNullException(nameof(accessor));

    // Outside a request there is nobody.
    public ClaimsPrincipal User => _accessor.HttpContext?.User ?? new ClaimsPrincipal();
}
