using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Videomatic.Cli;

/// <summary>The app's API, with every way it can let the person down turned into a message.</summary>
public sealed class AppClient(SignIn signIn, string refusedMessage = Messages.SavedTokenRefused) : IDisposable
{
    private const string TokenScheme = "Bearer";
    private const string VideosPath = "videos";

    private readonly Uri _address = signIn.Address;
    private readonly HttpClient _http = Connect(signIn, refusedMessage);
    private readonly string _refusedMessage = refusedMessage;

    public async Task<IReadOnlyList<Video>> List(CancellationToken cancellationToken)
    {
        using var response = await Send(new HttpRequestMessage(HttpMethod.Get, VideosPath), cancellationToken);
        return await Read<Video[]>(response, cancellationToken);
    }

    public async Task<AddedVideo> Add(string address, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, VideosPath)
        {
            Content = JsonContent.Create(new { address }),
        };
        using var response = await Send(request, cancellationToken);
        var video = await Read<Video>(response, cancellationToken);
        return new AddedVideo(video, IsNew: response.StatusCode == HttpStatusCode.Created);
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

    private async Task<HttpResponseMessage> Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            using (request)
            {
                response = await _http.SendAsync(request, cancellationToken);
            }
        }
        catch (HttpRequestException)
        {
            throw new CommandFailedException(Messages.CannotReach(_address));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The client gave up waiting.
            throw new CommandFailedException(Messages.CannotReach(_address));
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            throw new CommandFailedException(response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => _refusedMessage,
                HttpStatusCode.BadRequest => (await Read<Problem>(response, cancellationToken)).Detail
                    ?? Messages.UnexpectedAnswer(_address, (int)response.StatusCode),
                var status => Messages.UnexpectedAnswer(_address, (int)status),
            });
        }
    }

    private async Task<T> Read<T>(HttpResponseMessage response, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
                ?? throw new CommandFailedException(Messages.NotTheApp(_address));
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new CommandFailedException(Messages.NotTheApp(_address));
        }
    }
}
