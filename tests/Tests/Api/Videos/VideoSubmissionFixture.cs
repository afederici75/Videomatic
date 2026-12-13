using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Api.Videos;

public sealed class VideoSubmissionFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private readonly StoppedClock _clock = new();

    [Fact]
    public async Task A_failed_video_submitted_again_starts_over_and_shows_nothing_of_its_failure()
    {
        var id = await AddFailedAsync();
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync("/videos", new { address = "BaOAjmj1Sdk" }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var submitted = await response.Content.ReadFromJsonAsync<SubmitVideoCommand.Response>(Json.Options, Cancellation);
        Assert.Equal((id, "Submitted"), (submitted!.Id, submitted.State));
        var video = (await FindAsync(id))!;
        Assert.Equal((VideoState.Submitted, null), (video.State, video.FailureReason));
        Assert.All(video.Jobs, job => Assert.Equal(
            (JobState.Waiting, 0, null), (job.State, job.Attempts, job.LastError)));
        Assert.Equal(["BaOAjmj1Sdk"], YouTube.Asked);
    }

    [Fact]
    public async Task A_failed_video_youtube_still_refuses_is_refused_and_stays_failed()
    {
        var id = await AddFailedAsync();
        YouTube.RefusesNext("Private video.");
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync("/videos", new { address = "BaOAjmj1Sdk" }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("Private video.", problem!.Detail);
        var video = (await FindAsync(id))!;
        Assert.Equal((VideoState.Failed, "Removed by the uploader."), (video.State, video.FailureReason));
    }

    [Fact]
    public async Task A_submitted_video_is_listed_as_submitted()
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var submitted = await response.Content.ReadFromJsonAsync<SubmitVideoCommand.Response>(Json.Options, Cancellation);
        var listed = Assert.Single(
            (await client.GetFromJsonAsync<ListVideosQuery.Item[]>("/videos", Json.Options, Cancellation))!);
        Assert.True(listed.Id.Value > 0);
        Assert.Equal(
            new ListVideosQuery.Item(
                listed.Id, "youtube", "BaOAjmj1Sdk", "https://www.youtube.com/watch?v=BaOAjmj1Sdk", Title: null, "Submitted",
                Reason: null),
            listed);
        Assert.Equal(
            new SubmitVideoCommand.Response(
                listed.Id, "youtube", "BaOAjmj1Sdk", "https://www.youtube.com/watch?v=BaOAjmj1Sdk", "Submitted"),
            submitted);
    }

    // The other tests read the app's own response types, so only this one notices a renamed field.
    [Fact]
    public async Task A_video_is_sent_under_these_field_names()
    {
        using var client = App.CreateClient(AccessToken);

        var submitted = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);
        var one = await submitted.Content.ReadAsStringAsync(Cancellation);
        var all = await client.GetStringAsync("/videos", Cancellation);

        var id = (await submitted.Content.ReadFromJsonAsync<SubmitVideoCommand.Response>(Json.Options, Cancellation))!.Id.Value;
        var expected = $$"""{"id":{{id}},"provider":"youtube","providerVideoId":"BaOAjmj1Sdk","address":"https://www.youtube.com/watch?v=BaOAjmj1Sdk","state":"Submitted"}""";
        // A listed Video says more: its title and why it failed or waits, both empty for one just added.
        var listed = $$"""{"id":{{id}},"provider":"youtube","providerVideoId":"BaOAjmj1Sdk","address":"https://www.youtube.com/watch?v=BaOAjmj1Sdk","title":null,"state":"Submitted","reason":null}""";
        Assert.Equal(expected, one);
        Assert.Equal($"[{listed}]", all);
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
        var video = await response.Content.ReadFromJsonAsync<SubmitVideoCommand.Response>(Json.Options, Cancellation);
        Assert.Equal("-aOAjmj1S_k", video!.ProviderVideoId);
        Assert.Equal("https://www.youtube.com/watch?v=-aOAjmj1S_k", video.Address);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=BaOAjmj1Sdk&t=10s")]
    [InlineData("BaOAjmj1Sdk")]
    public async Task Submitting_a_known_video_is_refused_and_changes_nothing(string again)
    {
        using var client = App.CreateClient(AccessToken);
        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);
        var before = await client.GetStringAsync("/videos", Cancellation);

        var second = await client.PostAsJsonAsync("/videos", new { address = again }, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("Already in the library.", problem!.Detail);
        Assert.Equal(before, await client.GetStringAsync("/videos", Cancellation));
    }

    [Fact]
    public async Task A_video_is_added_after_asking_youtube_about_it_once()
    {
        using var client = App.CreateClient(AccessToken);

        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        Assert.Equal(["BaOAjmj1Sdk"], YouTube.Asked);
    }

    [Fact]
    public async Task A_video_that_is_live_is_refused_and_saves_nothing()
    {
        YouTube.RefusesNext("Cannot add a live video.");
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("Cannot add a live video.", problem!.Detail);
        Assert.Empty((await client.GetFromJsonAsync<ListVideosQuery.Item[]>("/videos", Json.Options, Cancellation))!);
    }

    [Fact]
    public async Task A_video_is_refused_and_nothing_saved_when_youtube_gives_no_details()
    {
        YouTube.FailsNext("Unable to download webpage");
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal(
            "Could not add this video: Unable to download webpage",
            problem!.Detail);
        Assert.Empty((await client.GetFromJsonAsync<ListVideosQuery.Item[]>("/videos", Json.Options, Cancellation))!);
    }

    [Fact]
    public async Task A_known_video_is_refused_without_asking_youtube_again()
    {
        using var client = App.CreateClient(AccessToken);
        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        var second = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(["BaOAjmj1Sdk"], YouTube.Asked);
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
        Assert.Single((await client.GetFromJsonAsync<ListVideosQuery.Item[]>("/videos", Json.Options, Cancellation))!);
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
        Assert.Empty((await client.GetFromJsonAsync<ListVideosQuery.Item[]>("/videos", Json.Options, Cancellation))!);
    }

    private async Task<VideoId> AddFailedAsync()
    {
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Details, _clock);
            video.JobGaveUp(JobKind.Details, "Removed by the uploader.", _clock);
            video.Failed();
        });
        return id;
    }
}
