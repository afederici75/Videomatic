namespace Videomatic.Tests.Support;

/// <summary>The app's API, as a test asks it about Videos.</summary>
public sealed class Library(HttpClient client)
{
    private readonly HttpClient _client = client ?? throw new ArgumentNullException(nameof(client));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async Task<SubmitVideoResponse> Submit(string youTubeId)
    {
        var response = await _client.PostAsJsonAsync("/videos", new { address = youTubeId }, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SubmitVideoResponse>(Cancellation))!;
    }

    public async Task<HttpStatusCode> TrySubmit(string youTubeId) =>
        (await _client.PostAsJsonAsync("/videos", new { address = youTubeId }, Cancellation)).StatusCode;

    public async Task<GetVideoResponse> Get(SubmitVideoResponse video) =>
        (await _client.GetFromJsonAsync<GetVideoResponse>($"/videos/{video.Id.Value}", Cancellation))!;

    public async Task<IReadOnlyList<VideoListItem>> List() =>
        (await _client.GetFromJsonAsync<VideoListItem[]>("/videos", Cancellation))!;

    /// <summary>Waits until the Video is as described, and gives it back as it then is.</summary>
    public async Task<GetVideoResponse> WaitFor(
        SubmitVideoResponse video, Func<GetVideoResponse, bool> reached, string awaited)
    {
        GetVideoResponse? seen = null;
        await Wait.Until(
            async () => reached(seen = await Get(video)),
            $"{awaited} of {video.ProviderVideoId}");
        return seen!;
    }

    public Task<GetVideoResponse> WaitForNote(SubmitVideoResponse video) =>
        WaitFor(video, now => now.Jobs is [{ State: "Succeeded" }], "the note");

    public Task<GetVideoResponse> WaitForFailed(SubmitVideoResponse video) =>
        WaitFor(video, now => now.State == "Failed", "the failure");
}
