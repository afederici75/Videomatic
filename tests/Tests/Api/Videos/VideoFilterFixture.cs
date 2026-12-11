namespace Videomatic.Tests.Api.Videos;

public sealed class VideoFilterFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Theory]
    [InlineData("-aOAjmj1S_k")]
    [InlineData("https://youtu.be/-aOAjmj1S_k?t=42")]
    [InlineData("www.youtube.com/watch?v=-aOAjmj1S_k")]
    public async Task A_video_is_found_by_its_youtube_id_or_any_address(string asked)
    {
        using var client = await ClientWithTwoVideos();

        var listed = await client.GetFromJsonAsync<ListVideosQuery.Item[]>(
            $"/videos?video={Uri.EscapeDataString(asked)}", Json.Options, Cancellation);

        Assert.Equal("-aOAjmj1S_k", Assert.Single(listed!).ProviderVideoId);
    }

    [Theory]
    [InlineData("aaaaaaaaaaa")]
    [InlineData("-AOAJMJ1S_K")]
    [InlineData("https://youtu.be/aaaaaaaaaaa")]
    public async Task Asking_for_a_video_that_is_not_there_finds_nothing(string asked)
    {
        using var client = await ClientWithTwoVideos();

        var listed = await client.GetFromJsonAsync<ListVideosQuery.Item[]>(
            $"/videos?video={Uri.EscapeDataString(asked)}", Json.Options, Cancellation);

        Assert.Empty(listed!);
    }

    [Theory]
    [InlineData("https://vimeo.com/76979871")]
    [InlineData("not a video")]
    [InlineData("")]
    public async Task Asking_for_what_cannot_be_a_video_is_refused(string asked)
    {
        using var client = await ClientWithTwoVideos();

        var response = await client.GetAsync($"/videos?video={Uri.EscapeDataString(asked)}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("Only YouTube addresses and IDs are accepted.", problem!.Detail);
    }

    private async Task<HttpClient> ClientWithTwoVideos()
    {
        var client = App.CreateClient(AccessToken);
        foreach (var address in new[] { "https://youtu.be/BaOAjmj1Sdk", "https://youtu.be/-aOAjmj1S_k" })
        {
            var response = await client.PostAsJsonAsync("/videos", new { address }, Cancellation);
            response.EnsureSuccessStatusCode();
        }

        return client;
    }
}
