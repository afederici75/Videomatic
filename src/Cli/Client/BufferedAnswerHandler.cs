namespace Videomatic.Cli.Client;

/// <summary>
/// Reads the whole answer before passing it on, so that the client's time limit covers all of it and one cut
/// short is noticed here. The generated client would otherwise stop at the headers.
/// </summary>
internal sealed class BufferedAnswerHandler() : DelegatingHandler(new HttpClientHandler())
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        await response.Content.LoadIntoBufferAsync(cancellationToken);
        return response;
    }
}
