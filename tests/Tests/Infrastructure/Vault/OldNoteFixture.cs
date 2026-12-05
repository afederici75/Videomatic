using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos;

namespace Videomatic.Tests.Infrastructure.Vault;

public sealed class OldNoteFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Notes = "Videomatic/Videos";

    private readonly StoppedClock _clock = new();

    protected override bool RunsJobs => true;

    [Theory]
    [InlineData("videomatic_id: BaOAjmj1Sdk")]
    [InlineData("videomatic_id: \"BaOAjmj1Sdk\"")]
    [InlineData("videomatic_id:   BaOAjmj1Sdk  ")]
    public async Task An_older_note_of_the_video_is_set_aside_and_a_new_one_is_written(string idLine)
    {
        // As Obsidian may write the properties once the person has edited them.
        await WriteAsync("Tides.md", $"---\n{idLine}\ntitle: Tides\nrating: 5\n---\n# Tides\n\nMy own words.\n");
        YouTube.Answers(new VideoDetails("Tides", null, null, null));

        await SubmitAsync("BaOAjmj1Sdk");

        Assert.Equal(["Tides (old).md", "Tides.md"], await WaitForNotesAsync());
        Assert.Equal(
            "---\nvideomatic_id: \"old-BaOAjmj1Sdk\"\ntitle: Tides\nrating: 5\n---\n# Tides\n\nMy own words.\n",
            await ReadAsync("Tides (old).md"));
        Assert.StartsWith("---\nvideomatic_id: \"BaOAjmj1Sdk\"\n", await ReadAsync("Tides.md"));
    }

    [Fact]
    public async Task A_set_aside_note_whose_name_is_taken_gets_a_number()
    {
        await WriteAsync("Tides (old).md", "Mine");
        await WriteAsync("Tides.md", "---\nvideomatic_id: BaOAjmj1Sdk\n---\n");
        YouTube.Answers(new VideoDetails("Tides", null, null, null));

        await SubmitAsync("BaOAjmj1Sdk");

        Assert.Equal(["Tides (old) 2.md", "Tides (old).md", "Tides.md"], await WaitForNotesAsync());
        Assert.Equal("Mine", await ReadAsync("Tides (old).md"));
        Assert.Equal("---\nvideomatic_id: \"old-BaOAjmj1Sdk\"\n---\n", await ReadAsync("Tides (old) 2.md"));
    }

    [Fact]
    public async Task Every_older_note_of_the_video_is_set_aside()
    {
        await WriteAsync("Tides.md", "---\nvideomatic_id: BaOAjmj1Sdk\n---\n");
        await WriteAsync("Waves.md", "---\nvideomatic_id: BaOAjmj1Sdk\n---\n");
        YouTube.Answers(new VideoDetails("Tides", null, null, null));

        await SubmitAsync("BaOAjmj1Sdk");

        Assert.Equal(["Tides (old).md", "Tides.md", "Waves (old).md"], await WaitForNotesAsync());
    }

    [Fact]
    public async Task Notes_of_other_videos_and_files_that_only_look_like_notes_are_left_alone()
    {
        Dictionary<string, string> left = new()
        {
            [$"{Notes}/Other.md"] = "---\nvideomatic_id: dQw4w9WgXcQ\n---\n",
            [$"{Notes}/Old.md"] = "---\nvideomatic_id: old-BaOAjmj1Sdk\n---\n",
            [$"{Notes}/Mention.md"] = "videomatic_id: BaOAjmj1Sdk\n",
            [$"{Notes}/Body.md"] = "---\ntitle: Tides\n---\nvideomatic_id: BaOAjmj1Sdk\n",
            [$"{Notes}/Open.md"] = "---\nvideomatic_id: BaOAjmj1Sdk\n",
            [$"{Notes}/Text.txt"] = "---\nvideomatic_id: BaOAjmj1Sdk\n---\n",
            [$"{Notes}/Inner/Deep.md"] = "---\nvideomatic_id: BaOAjmj1Sdk\n---\n",
            ["Science/Tides.md"] = "---\nvideomatic_id: BaOAjmj1Sdk\n---\n",
        };
        foreach (var (file, text) in left)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Vault.At(file))!);
            await File.WriteAllTextAsync(Vault.At(file), text, Cancellation);
        }

        YouTube.Answers(new VideoDetails("Tides", null, null, null));

        await SubmitAsync("BaOAjmj1Sdk");

        Assert.Equal(["Body.md", "Mention.md", "Old.md", "Open.md", "Other.md", "Tides.md"], await WaitForNotesAsync());
        foreach (var (file, text) in left)
        {
            Assert.Equal(text, await File.ReadAllTextAsync(Vault.At(file), Cancellation));
        }
    }

    [Fact]
    public async Task A_note_that_is_gone_once_listed_is_passed_over()
    {
        // Listed in the folder, but there is nothing to read, as with a note Obsidian removes meanwhile.
        Directory.CreateDirectory(Vault.At(Notes));
        File.CreateSymbolicLink(Vault.At($"{Notes}/Gone.md"), Vault.At("Nowhere.md"));
        YouTube.Answers(new VideoDetails("Tides", null, null, null));

        await SubmitAsync("BaOAjmj1Sdk");

        Assert.Equal(["Gone.md", "Tides.md"], await WaitForNotesAsync());
    }

    protected override void Register(IServiceCollection services) => services.AddSingleton<TimeProvider>(_clock);

    private async Task WriteAsync(string name, string text)
    {
        Directory.CreateDirectory(Vault.At(Notes));
        await File.WriteAllTextAsync(Vault.At($"{Notes}/{name}"), text, Cancellation);
    }

    private Task<string> ReadAsync(string name) => File.ReadAllTextAsync(Vault.At($"{Notes}/{name}"), Cancellation);

    private async Task SubmitAsync(string address)
    {
        using var client = App.CreateClient(AccessToken);
        var response = await client.PostAsJsonAsync("/videos", new { address }, Cancellation);
        response.EnsureSuccessStatusCode();
    }

    // Once the Video has its details, as the older note is in two places for a moment while it is set aside.
    // The worker waits by the stopped clock, so it looks again only as the clock moves.
    private async Task<IReadOnlyList<string>> WaitForNotesAsync()
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (!Logs.Entries.Any(entry => entry.Message.EndsWith(" has its details", StringComparison.Ordinal)))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), limit.Token);
            _clock.Advance(TimeSpan.FromMilliseconds(500));
        }

        return Names();
    }

    private List<string> Names() => Directory.Exists(Vault.At(Notes))
        ? [.. Directory.EnumerateFiles(Vault.At(Notes), "*.md").Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)]
        : [];
}
