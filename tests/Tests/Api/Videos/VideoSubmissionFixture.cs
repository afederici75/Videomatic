namespace Videomatic.Tests.Api.Videos;

public sealed class VideoSubmissionFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_submitted_video_is_listed_as_importing()
    {
        // Its Import is held at the first Job, so that nothing about it changes while it is looked at.
        YouTube.HoldsNext();
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var submitted = await response.Content.ReadFromJsonAsync<SubmitVideoResponse>(Cancellation);
        var listed = Assert.Single(
            (await client.GetFromJsonAsync<VideoListItem[]>("/videos", Cancellation))!);
        Assert.True(listed.Id.Value > 0);
        Assert.Equal(
            new VideoListItem(
                listed.Id, "youtube", "BaOAjmj1Sdk", "https://www.youtube.com/watch?v=BaOAjmj1Sdk", null,
                "Importing", null),
            listed);
        Assert.Equal(
            new SubmitVideoResponse(
                listed.Id, "youtube", "BaOAjmj1Sdk", "https://www.youtube.com/watch?v=BaOAjmj1Sdk", "Importing"),
            submitted);
    }

    // The other tests read the app's own response types, so only this one notices a renamed field.
    [Fact]
    public async Task A_video_is_sent_under_these_field_names()
    {
        YouTube.HoldsNext();
        using var client = App.CreateClient(AccessToken);

        var submitted = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        var id = (await submitted.Content.ReadFromJsonAsync<SubmitVideoResponse>(Cancellation))!.Id.Value;
        var added = await submitted.Content.ReadAsStringAsync(Cancellation);
        var all = await client.GetStringAsync("/videos", Cancellation);
        var one = await client.GetStringAsync($"/videos/{id}", Cancellation);

        var same = $$"""
            {"id":{{id}},"provider":"youtube","providerVideoId":"BaOAjmj1Sdk","address":"https://www.youtube.com/watch?v=BaOAjmj1Sdk"
            """;
        Assert.Equal(same + ",\"state\":\"Importing\"}", added);
        var watched = same + ",\"title\":null,\"state\":\"Importing\",\"reason\":null";
        const string Jobs = """
            ,"jobs":[{"lane":"Details","state":"Running","attempt":1,"duration":null,"error":null}]}
            """;
        Assert.Equal($"[{watched}}}]", all);
        Assert.Equal(watched + Jobs, one);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=-aOAjmj1S_k")]
    [InlineData("https://youtube.com/watch?v=-aOAjmj1S_k&t=42s&list=PL0123456789")]
    [InlineData("https://www.youtube.com/watch?feature=shared&v=-aOAjmj1S_k")]
    [InlineData("https://m.youtube.com/watch?v=-aOAjmj1S_k")]
    [InlineData("https://music.youtube.com/watch?v=-aOAjmj1S_k")]
    [InlineData("http://www.youtube.com/watch?v=-aOAjmj1S_k")]
    [InlineData("https://youtu.be/-aOAjmj1S_k")]
    [InlineData("https://youtu.be/-aOAjmj1S_k?si=AbCdEfGh&t=42")]
    [InlineData("https://www.youtube.com/shorts/-aOAjmj1S_k")]
    [InlineData("https://www.youtube.com/live/-aOAjmj1S_k?feature=share")]
    [InlineData("https://www.youtube.com/embed/-aOAjmj1S_k")]
    [InlineData("https://www.youtube-nocookie.com/embed/-aOAjmj1S_k")]
    [InlineData("https://www.youtube.com/v/-aOAjmj1S_k")]
    [InlineData("HTTPS://WWW.YOUTUBE.COM/watch?v=-aOAjmj1S_k")]
    [InlineData("youtu.be/-aOAjmj1S_k")]
    [InlineData("youtu.be/-aOAjmj1S_k?ref=https://example.org")]
    [InlineData("www.youtube.com/watch?v=-aOAjmj1S_k")]
    [InlineData("-aOAjmj1S_k")]
    [InlineData("  https://youtu.be/-aOAjmj1S_k\n")]
    public async Task A_youtube_id_or_any_link_style_stands_for_the_same_video(string address)
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync("/videos", new { address }, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var video = await response.Content.ReadFromJsonAsync<SubmitVideoResponse>(Cancellation);
        Assert.Equal("-aOAjmj1S_k", video!.ProviderVideoId);
        Assert.Equal("https://www.youtube.com/watch?v=-aOAjmj1S_k", video.Address);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=BaOAjmj1Sdk&t=10s")]
    [InlineData("BaOAjmj1Sdk")]
    public async Task Submitting_a_known_video_is_refused_and_changes_nothing(string again)
    {
        YouTube.HoldsNext();
        using var client = App.CreateClient(AccessToken);
        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        var before = await client.GetStringAsync("/videos", Cancellation);

        var second = await client.PostAsJsonAsync("/videos", new { address = again }, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("Already in the library.", problem!.Detail);
        Assert.Equal(before, await client.GetStringAsync("/videos", Cancellation));
    }

    [Fact]
    public async Task Videos_whose_ids_differ_only_in_capitals_are_two_videos()
    {
        using var client = App.CreateClient(AccessToken);
        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        var response = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/baoajmj1sdk" }, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task The_same_video_submitted_many_times_at_once_is_added_once()
    {
        const int Submissions = 12;
        using var client = App.CreateClient(AccessToken);

        var responses = await Task.WhenAll(Enumerable.Range(0, Submissions).Select(_ =>
            client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(Submissions - 1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Single((await client.GetFromJsonAsync<VideoListItem[]>("/videos", Cancellation))!);
    }

    [Theory]
    [InlineData("https://vimeo.com/76979871")]
    [InlineData("https://youtube.com.example.org/watch?v=BaOAjmj1Sdk")]
    [InlineData("https://example.org/watch?v=BaOAjmj1Sdk")]
    [InlineData("https://www.youtube.com/")]
    [InlineData("https://www.youtube.com/playlist?list=PL0123456789")]
    [InlineData("https://www.youtube.com/@somechannel")]
    [InlineData("https://www.youtube.com/watch")]
    [InlineData("https://www.youtube.com/embed/videoseries?list=PL0123456789")]
    [InlineData("https://www.youtube.com/embed/live_stream?channel=UC0123456789")]
    [InlineData("https://www.youtube.com/watch?v=tooShort")]
    [InlineData("https://youtu.be/muchTooLongToBeAnId")]
    [InlineData("https://youtu.be/BaOAjmj1Sd!")]
    [InlineData("https://youtu.be/BaOAjmj1Sdk/more")]
    [InlineData("ftp://youtu.be/BaOAjmj1Sdk")]
    [InlineData("not an address")]
    [InlineData("")]
    [InlineData(null)]
    public async Task What_is_neither_a_youtube_id_nor_a_video_address_is_refused(string? address)
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync("/videos", new { address }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("Only YouTube addresses and IDs are accepted.", problem!.Detail);
        Assert.Empty((await client.GetFromJsonAsync<VideoListItem[]>("/videos", Cancellation))!);
    }
}
