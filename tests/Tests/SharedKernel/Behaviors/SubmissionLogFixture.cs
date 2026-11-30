using System.Text.RegularExpressions;

namespace Videomatic.Tests.SharedKernel.Behaviors;

/// <summary>What the log of a submission says, from the request to the handler.</summary>
public sealed partial class SubmissionLogFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    private const string Address = "https://youtu.be/BaOAjmj1Sdk?si=private";

    [Fact]
    public async Task A_submission_says_who_asked_for_which_video_how_long_it_took_and_what_followed()
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);

        var id = (await response.Content.ReadFromJsonAsync<SubmitVideoResponse>(Cancellation))!.Id;
        await WaitForEventsAsync(saved => saved is [{ Status: "Succeeded" }]);
        await WaitFor(() => Told().Any(message => message.StartsWith("Published ", StringComparison.Ordinal)));
        var about = $"(VideoId {id}, YouTube BaOAjmj1Sdk)";
        Assert.Equal(
            [
                "Started SubmitVideoCommand for owner (YouTube BaOAjmj1Sdk)",
                $"Finished SubmitVideoCommand with Created in N ms {about}",
                $"Publishing VideoCreatedEvent #1, attempt 1 of 3 {about}",
                $"Started LogVideoCreatedHandler {about}",
                $"Video {id} (YouTube BaOAjmj1Sdk) was created",
                $"Finished LogVideoCreatedHandler in N ms {about}",
                $"Published VideoCreatedEvent #1 in N ms {about}",
            ],
            Told());
    }

    [Fact]
    public async Task A_duplicate_says_which_video_and_why_it_was_refused()
    {
        using var client = App.CreateClient(AccessToken);
        await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);

        await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);

        Assert.Contains(
            "Finished SubmitVideoCommand with Conflict in N ms (YouTube BaOAjmj1Sdk): Already saved.", Told());
    }

    [Fact]
    public async Task An_address_that_names_no_video_says_why_without_repeating_it()
    {
        using var client = App.CreateClient(AccessToken);

        await client.PostAsJsonAsync("/videos", new { address = "https://example.org/private" }, Cancellation);

        Assert.Equal(
            [
                "Started SubmitVideoCommand for owner",
                "Finished SubmitVideoCommand with Invalid in N ms: Only YouTube addresses and IDs are accepted.",
            ],
            Told());
    }

    // What the app says of its own work, in the order it says it, with the times left out.
    private List<string> Told() =>
    [
        .. Logs.Entries
            .Where(entry => entry.Category.StartsWith("Videomatic.", StringComparison.Ordinal)
                && entry.Level >= LogLevel.Information)
            .Select(entry => Duration().Replace(entry.Message, "N ms")),
    ];

    private static async Task WaitFor(Func<bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }
    }

    [GeneratedRegex(@"\b\d+ ms\b")]
    private static partial Regex Duration();
}
