using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Refit;
using Videomatic.Cli.Generated;

namespace Videomatic.Cli.Client;

/// <summary>
/// Makes the client of the app's API, which is generated from the app's description of it. Every way a call can
/// let the person down ends in a <see cref="CommandFailedException"/> that says what to tell them.
/// </summary>
public static class AppClient
{
    private const string TokenScheme = "Bearer";

    // As long as the HTTP client itself waits by default.
    private static readonly TimeSpan DefaultPatience = TimeSpan.FromSeconds(100);

    // An answer that lacks what its type needs did not come from the app.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <param name="signIn">Where the app is, and the token it asks for.</param>
    /// <param name="refusedMessage">What to say if the app refuses the token.</param>
    /// <param name="patience">How long the app may take to answer before it counts as unreachable.</param>
    public static IVideomaticApi Connect(
        SignIn signIn, string refusedMessage = Messages.SavedTokenRefused, TimeSpan? patience = null)
    {
        ArgumentNullException.ThrowIfNull(signIn);
        // A header cannot carry such a token, so the app could not accept it either.
        if (signIn.Token.Length == 0 || !Ascii.IsValid(signIn.Token) || signIn.Token.Any(char.IsControl))
        {
            throw new CommandFailedException(refusedMessage);
        }

        var http = new HttpClient(new BufferedAnswerHandler())
        {
            BaseAddress = signIn.Address,
            Timeout = patience ?? DefaultPatience,
        };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TokenScheme, signIn.Token);
        return RestService.ForGenerated<IVideomaticApi>(http, Settings(signIn.Address, refusedMessage));
    }

    // Refit asks these what to throw: for an answer that is an error, one it cannot read, and none at all.
    private static RefitSettings Settings(Uri address, string refusedMessage) => new()
    {
        ContentSerializer = new SystemTextJsonContentSerializer(Json),
        ExceptionFactory = async response => response.IsSuccessStatusCode
            ? null
            : new CommandFailedException(await ExplainAsync(response, address, refusedMessage)),
        DeserializationExceptionFactory = (_, _) =>
            ValueTask.FromResult<Exception?>(new CommandFailedException(Messages.NotTheApp(address))),
        TransportExceptionFactory = (_, exception, cancellationToken) => cancellationToken.IsCancellationRequested
            ? exception
            : new AppUnreachableException(Messages.CannotReach(address)),
    };

    private static async Task<string> ExplainAsync(HttpResponseMessage response, Uri address, string refusedMessage)
    {
        var unexpected = Messages.UnexpectedAnswer(address, (int)response.StatusCode);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return refusedMessage;
        }

        // Only a refusal of what was sent comes with a reason for the person.
        if (response.StatusCode is not (HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.Conflict))
        {
            return unexpected;
        }

        try
        {
            var problem = JsonSerializer.Deserialize<Problem>(await response.Content.ReadAsStringAsync(), Json);
            return problem?.Detail ?? unexpected;
        }
        catch (JsonException)
        {
            return Messages.NotTheApp(address);
        }
    }
}
