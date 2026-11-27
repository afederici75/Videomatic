namespace Videomatic.Cli.Videos;

/// <summary>Asks the app for the Videos, which are then read as they arrive.</summary>
internal sealed class ListVideosOverHttpHandler(AppClient app)
    : IQueryHandler<ListVideosQuery, IAsyncEnumerable<ListVideosResponse>>
{
    private readonly AppClient _app = app;

    public async Task<IAsyncEnumerable<ListVideosResponse>> Handle(
        ListVideosQuery query, CancellationToken cancellationToken)
    {
        var path = query.AddressOrId is null ? VideoRoutes.Videos : VideoRoutes.Named(query.AddressOrId);
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        var response = await _app.Send(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return _app.ReadMany<ListVideosResponse>(response, cancellationToken);
        }

        using (response)
        {
            throw _app.Unexpected(response);
        }
    }
}
