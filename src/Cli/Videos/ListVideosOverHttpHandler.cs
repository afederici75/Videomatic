namespace Videomatic.Cli.Videos;

/// <summary>Asks the app for the Videos and turns its answer back into the query's result.</summary>
internal sealed class ListVideosOverHttpHandler(AppClient app)
    : IQueryHandler<ListVideosQuery, Result<IReadOnlyList<ListVideosQuery.Item>>>
{
    private readonly AppClient _app = app ?? throw new ArgumentNullException(nameof(app));

    public async Task<Result<IReadOnlyList<ListVideosQuery.Item>>> Handle(
        ListVideosQuery query, CancellationToken cancellationToken)
    {
        using var response = await _app.Send(new HttpRequestMessage(HttpMethod.Get, VideoRoutes.Videos), cancellationToken);
        return Result.Success<IReadOnlyList<ListVideosQuery.Item>>(
            await _app.Read<ListVideosQuery.Item[]>(response, cancellationToken));
    }
}
