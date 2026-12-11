namespace Videomatic.Cli.Videos;

/// <summary>Asks the app for the Videos, which are then read as they arrive.</summary>
internal sealed class ListVideosOverHttpHandler(AppClient app)
    : IQueryHandler<ListVideosQuery, IAsyncEnumerable<ListVideosQuery.Item>>
{
    private readonly AppClient _app = app ?? throw new ArgumentNullException(nameof(app));

    public async Task<IAsyncEnumerable<ListVideosQuery.Item>> Handle(
        ListVideosQuery query, CancellationToken cancellationToken)
    {
        var path = query.AddressOrId is null ? VideoRoutes.Videos : VideoRoutes.Named(query.AddressOrId);
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        var response = await _app.Send(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return _app.ReadMany<ListVideosQuery.Item>(response, cancellationToken);
        }

        using (response)
        {
            throw new CommandFailedException(await _app.ReadRefusal(response, cancellationToken));
        }
    }
}
