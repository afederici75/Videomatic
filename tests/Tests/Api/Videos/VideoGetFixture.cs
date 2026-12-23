using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Api.Videos;

public sealed class VideoGetFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_video_is_got_by_its_id()
    {
        using var client = App.CreateClient(AccessToken);
        await SubmitAsync(client, "https://youtu.be/BaOAjmj1Sdk");
        var second = await SubmitAsync(client, "https://youtu.be/-aOAjmj1S_k");

        var found = await client.GetFromJsonAsync<GetVideoQuery.Response>(
            $"/videos/{second.Id}", Cancellation);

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

    [Fact]
    public async Task A_new_videos_jobs_are_all_waiting()
    {
        using var client = App.CreateClient(AccessToken);
        var submitted = await SubmitAsync(client, "https://youtu.be/BaOAjmj1Sdk");

        var jobs = await JobsOfAsync(client, submitted.Id);

        Assert.Equal(
            [
                new GetVideoQuery.JobItem("Details", "Waiting", 0, "Waiting", 0, null, null),
                new GetVideoQuery.JobItem("Download", "Waiting", 0, "Waiting", 0, null, null),
                new GetVideoQuery.JobItem("Transcription", "Waiting", 0, "Waiting", 0, null, null),
            ],
            jobs);
    }

    [Fact]
    public async Task A_finished_job_says_how_long_it_took()
    {
        using var client = App.CreateClient(AccessToken);
        var clock = new StoppedClock();
        var id = await AddAsync(Video.Create(ProviderVideoId.Parse("BaOAjmj1Sdk"), clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, clock));
        clock.Advance(TimeSpan.FromSeconds(3));
        await ChangeAsync(id, video => video.DetailsFetched(FakeProvider.Details("Tides"), new NoteLocation("Videos/Tides.md"), clock));

        var jobs = await JobsOfAsync(client, id.Value);

        Assert.Equal(
            new GetVideoQuery.JobItem("Details", "Succeeded", 100, "Done", 1, TimeSpan.FromSeconds(3), null),
            jobs[0]);
    }

    [Fact]
    public async Task A_job_that_failed_an_attempt_says_why()
    {
        using var client = App.CreateClient(AccessToken);
        var clock = new StoppedClock();
        var id = await AddAsync(Video.Create(ProviderVideoId.Parse("BaOAjmj1Sdk"), clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, clock));
        await ChangeAsync(id, video => video.JobAttemptFailed(JobKind.Details, "Unable to download webpage", clock));

        var jobs = await JobsOfAsync(client, id.Value);

        Assert.Equal(
            new GetVideoQuery.JobItem(
                "Details", "Waiting", 0, "Waiting", 1, TimeSpan.Zero, "Unable to download webpage"),
            jobs[0]);
    }

    private async Task<IReadOnlyList<GetVideoQuery.JobItem>> JobsOfAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync<GetVideoQuery.Response>($"/videos/{id}", Cancellation))!.Jobs;

    private async Task<SubmitVideoCommand.Response> SubmitAsync(HttpClient client, string address)
    {
        var response = await client.PostAsJsonAsync("/videos", new { address }, Cancellation);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SubmitVideoCommand.Response>(Cancellation))!;
    }
}
