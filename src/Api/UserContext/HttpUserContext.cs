using System.Security.Claims;

namespace Videomatic.Api.UserContext;

/// <summary>Who sent the request being answered or, outside any request, the app itself.</summary>
internal sealed class HttpUserContext(IHttpContextAccessor accessor) : IUserContext
{
    private readonly IHttpContextAccessor _accessor = accessor ?? throw new ArgumentNullException(nameof(accessor));

    // Background work, such as an event handler, answers nobody.
    public ClaimsPrincipal User => _accessor.HttpContext?.User ?? App;

    private const string AppName = "videomatic";

    // Not authenticated, as nothing has proved who it is.
    private static readonly ClaimsPrincipal App = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, AppName)]));
}
