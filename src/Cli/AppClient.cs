using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Videomatic.Cli;

/// <summary>The app's API, with every way it can let the person down turned into a message.</summary>
public sealed class AppClient(SignIn signIn, string refusedMessage) : IDisposable
{
    private const string TokenScheme = "Bearer";

    private readonly Uri _address = signIn.Address;
    private readonly HttpClient _http = Connect(signIn, refusedMessage);
    private readonly string _refusedMessage = refusedMessage;

    /// <summary>
    /// Sends a request and returns once the answer starts to arrive. A success is returned, and so is
    /// a refusal of what was sent, for the caller to explain.
    /// </summary>
    public async Task<HttpResponseMessage> Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            using (request)
            {
                response = await _http.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
        }
        catch (HttpRequestException)
        {
            throw CannotReach();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The client gave up waiting.
            throw CannotReach();
        }

        if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.BadRequest)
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

    /// <summary>Reads a list one item at a time, as it arrives, then lets the response go.</summary>
    public async IAsyncEnumerable<T> ReadMany<T>(
        HttpResponseMessage response, [EnumeratorCancellation] CancellationToken cancellationToken)
        where T : class
    {
        using (response)
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var items = JsonSerializer
                .DeserializeAsyncEnumerable<T>(body, JsonSerializerOptions.Web, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);
            while (await MoveNext(items))
            {
                yield return items.Current ?? throw NotTheApp();
            }
        }
    }

    public void Dispose() => _http.Dispose();

    private static HttpClient Connect(SignIn signIn, string refusedMessage)
    {
        // A header cannot carry such a token, so the app could not accept it either.
        if (signIn.Token.Length == 0 || !Ascii.IsValid(signIn.Token) || signIn.Token.Any(char.IsControl))
        {
            throw new CommandFailedException(refusedMessage);
        }

        var http = new HttpClient { BaseAddress = signIn.Address };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TokenScheme, signIn.Token);
        return http;
    }

    private async ValueTask<bool> MoveNext<T>(IAsyncEnumerator<T> items)
    {
        try
        {
            return await items.MoveNextAsync();
        }
        catch (JsonException)
        {
            throw NotTheApp();
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw CannotReach();
        }
    }

    private CommandFailedException CannotReach() => new(Messages.CannotReach(_address));

    private CommandFailedException NotTheApp() => new(Messages.NotTheApp(_address));
}
