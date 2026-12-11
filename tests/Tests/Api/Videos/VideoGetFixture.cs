namespace Videomatic.Tests.Api.Videos;

public sealed class VideoGetFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_video_is_got_by_its_id()
    {
        using var client = App.CreateClient(AccessToken);
        await Submit(client, "https://youtu.be/BaOAjmj1Sdk");
        var second = await Submit(client, "https://youtu.be/-aOAjmj1S_k");

        var found = await client.GetFromJsonAsync<GetVideoQuery.Response>(
            $"/videos/{second.Id}", Json.Options, Cancellation);

        Assert.Equal((second.Id, "-aOAjmj1S_k"), (found!.Id, found.ProviderVideoId));
    }

    [Fact]
    public async Task An_id_no_video_has_is_not_found()
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.GetAsync("/videos/12345", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("There is no such Video.", problem!.Detail);
    }

    private async Task<SubmitVideoCommand.Response> Submit(HttpClient client, string address)
    {
        var response = await client.PostAsJsonAsync("/videos", new { address }, Cancellation);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SubmitVideoCommand.Response>(Json.Options, Cancellation))!;
    }
}
