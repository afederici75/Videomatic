using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Videomatic.Cli;

/// <summary>The app's API, with every way it can let the person down turned into a message.</summary>
public sealed class AppClient(SignIn signIn, string refusedMessage, TimeSpan patience) : IDisposable
{
    private const string TokenScheme = "Bearer";

    private readonly Uri _address = (signIn ?? throw new ArgumentNullException(nameof(signIn))).Address;
    private readonly HttpClient _http = Connect(signIn, refusedMessage, patience);
    private readonly string _refusedMessage = refusedMessage ?? throw new ArgumentNullException(nameof(refusedMessage));
    private readonly TimeSpan _patience = patience;

    /// <summary>
    /// Sends a request. A success is returned, and so is a refusal of what was sent, for the caller
    /// to explain with <see cref="ReadRefusal"/>.
    /// </summary>
    /// <param name="completion">Whether to wait for the whole answer, or only for it to start.</param>
    /// <param name="mayBeMissing">Whether "not found" is also an answer for the caller.</param>
    public async Task<HttpResponseMessage> Send(
        HttpRequestMessage request,
        HttpCompletionOption completion,
        CancellationToken cancellationToken,
        bool mayBeMissing = false)
    {
        HttpResponseMessage response;
        try
        {
            using (request)
            {
                response = await _http.SendAsync(request, completion, cancellationToken);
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

        if (response.IsSuccessStatusCode
            || response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict
            || (mayBeMissing && response.StatusCode == HttpStatusCode.NotFound))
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

    /// <summary>Reads a list one item at a time, as it arrives, then lets the response go.</summary>
    public async IAsyncEnumerable<T> ReadMany<T>(
        HttpResponseMessage response, [EnumeratorCancellation] CancellationToken cancellationToken)
        where T : class
    {
        using (response)
        {
            // The client's own limit ends once an answer starts, so each wait for more has one here.
            using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var items = JsonSerializer
                .DeserializeAsyncEnumerable<T>(body, JsonSerializerOptions.Web, silence.Token)
                .GetAsyncEnumerator(silence.Token);
            while (true)
            {
                silence.CancelAfter(_patience);
                if (!await MoveNext(items, cancellationToken))
                {
                    yield break;
                }

                // Time the person's side takes with an item is not the app's silence.
                silence.CancelAfter(Timeout.InfiniteTimeSpan);
                yield return items.Current ?? throw NotTheApp();
            }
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

        var http = new HttpClient { BaseAddress = signIn.Address, Timeout = patience };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TokenScheme, signIn.Token);
        return http;
    }

    private async ValueTask<bool> MoveNext<T>(IAsyncEnumerator<T> items, CancellationToken cancellationToken)
    {
        try
        {
            return await items.MoveNextAsync();
        }
        catch (JsonException)
        {
            throw NotTheApp();
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw CannotReach();
        }
    }

    private CommandFailedException CannotReach() => new(Messages.CannotReach(_address), isUnreachable: true);

    private CommandFailedException NotTheApp() => new(Messages.NotTheApp(_address));
}
