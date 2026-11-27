using System.Security.Claims;

namespace Videomatic.SharedKernel.UserContext;

/// <summary>
/// Who is acting when there is no request to say it. Background work names itself on the scope it runs
/// in, and the rows it saves carry that name.
/// </summary>
public sealed class BackgroundUser
{
    private const string AuthenticationType = "Background";

    public ClaimsPrincipal User { get; private set; } = new();

    public void ActAs(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, name), new Claim(ClaimTypes.Name, name)], AuthenticationType));
    }
}
