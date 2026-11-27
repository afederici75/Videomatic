using Videomatic.Application.Videos;

namespace Videomatic.Tests.Api.Imports;

public sealed class VideoNoteFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_submitted_video_gets_a_note_named_after_its_title()
    {
        YouTube.Answers(new VideoDetails(
            "How Tides Really Work", "Kitchen Table Science", new DateOnly(2026, 10, 14), TimeSpan.FromSeconds(724)));
        using var client = App.CreateClient(AccessToken);

        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        var note = await Vault.WaitForNote("Videomatic/Videos/How Tides Really Work.md");
        Assert.Equal(
            """
            ---
            videomatic_id: "BaOAjmj1Sdk"
            title: "How Tides Really Work"
            url: "https://www.youtube.com/watch?v=BaOAjmj1Sdk"
            channel: "Kitchen Table Science"
            uploaded: 2026-10-14
            duration: "12:04"
            tags:
              - youtube
            ---

            # How Tides Really Work

            ## My notes


            ## Transcript

            """,
            note);
    }
}
