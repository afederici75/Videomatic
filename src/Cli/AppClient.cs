using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Refit;
using Videomatic.Cli.Generated;

namespace Videomatic.Cli;

/// <summary>The app's API, with every way it can let the person down turned into a message.</summary>
public sealed class AppClient(SignIn signIn, string refusedMessage, TimeSpan patience) : IDisposable
{
    private const string TokenScheme = "Bearer";

    private readonly Uri _address = (signIn ?? throw new ArgumentNullException(nameof(signIn))).Address;
    private readonly HttpClient _http = Connect(signIn, refusedMessage, patience);
    private readonly string _refusedMessage = refusedMessage ?? throw new ArgumentNullException(nameof(refusedMessage));

    // Refit reads and writes no JSON until told how to find out what a type holds.
    private static readonly RefitSettings Settings = new()
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions(JsonSerializerOptions.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() }),
    };

    private IVideomaticApi? _api;

    /// <summary>The app's endpoints, as generated from its description of them.</summary>
    internal IVideomaticApi Api => _api ??= RestService.ForGenerated<IVideomaticApi>(_http, Settings);

    /// <summary>
    /// Calls the app. A success is returned, and so is a refusal of what was sent, for the caller
    /// to explain with <see cref="ReadRefusal"/>.
    /// </summary>
    public async Task<HttpResponseMessage> Send(
        Func<Task<HttpResponseMessage>> call, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await call();
        }
        catch (Exception exception) when (exception is HttpRequestException or ApiRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw CannotReach();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The client gave up waiting.
            throw CannotReach();
        }

        if (response.IsSuccessStatusCode
            || response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.Conflict)
        {
            return response;
        }

        using (response)
        {
            throw response.StatusCode == HttpStatusCode.Unauthorized
                ? new CommandFailedException(_refusedMessage)
                : Unexpected(response);
        }
    }

    public CommandFailedException Unexpected(HttpResponseMessage response) =>
        new(Messages.UnexpectedAnswer(_address, (int)response.StatusCode));

    /// <summary>Why the app refused what was sent.</summary>
    public async Task<string> ReadRefusal(HttpResponseMessage response, CancellationToken cancellationToken) =>
        (await Read<Problem>(response, cancellationToken)).Detail ?? throw Unexpected(response);

    public async Task<T> Read<T>(HttpResponseMessage response, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken) ?? throw NotTheApp();
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw NotTheApp();
        }
    }

    public void Dispose() => _http.Dispose();

    private static HttpClient Connect(SignIn signIn, string refusedMessage, TimeSpan patience)
    {
        // A header cannot carry such a token, so the app could not accept it either.
        if (signIn.Token.Length == 0 || !Ascii.IsValid(signIn.Token) || signIn.Token.Any(char.IsControl))
        {
            throw new CommandFailedException(refusedMessage);
        }

        var http = new HttpClient(new BufferedAnswerHandler()) { BaseAddress = signIn.Address, Timeout = patience };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TokenScheme, signIn.Token);
        return http;
    }

    private CommandFailedException CannotReach() => new(Messages.CannotReach(_address));

    private CommandFailedException NotTheApp() => new(Messages.NotTheApp(_address));
}
