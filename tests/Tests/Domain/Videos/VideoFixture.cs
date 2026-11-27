using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel;

namespace Videomatic.Tests.Domain.Videos;

public sealed class VideoFixture
{
    private static readonly ProviderVideoId Id = new(Provider.YouTube, "BaOAjmj1Sdk");

    [Fact]
    public void A_new_video_is_importing()
    {
        var video = Video.Create(Id, "https://www.youtube.com/watch?v=BaOAjmj1Sdk");

        Assert.Equal(VideoState.Importing, video.State);
        Assert.Equal(Id, video.ProviderVideoId);
    }

    [Fact]
    public void A_video_needs_the_providers_id()
    {
        Assert.Throws<DomainException>(() => Video.Create(null!, "https://www.youtube.com/watch?v=BaOAjmj1Sdk"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_video_needs_an_address(string? address)
    {
        Assert.Throws<DomainException>(() => Video.Create(Id, address!));
    }

    private const string Address = "https://www.youtube.com/watch?v=BaOAjmj1Sdk";

    private static readonly NoteLocation Note = new("Videomatic/Videos/Tides.md");

    private static Video Failed()
    {
        var video = Video.Create(Id, Address);
        video.Fail("Private video.");
        video.TakeEvents();
        return video;
    }

    [Fact]
    public void A_new_video_says_it_was_submitted()
    {
        var video = Video.Create(Id, Address);

        Assert.IsType<VideoSubmittedEvent>(Assert.Single(video.TakeEvents()));
        Assert.Empty(video.TakeEvents());
    }

    [Fact]
    public void A_failed_video_keeps_the_reason_and_forgets_its_note()
    {
        var video = Video.Create(Id, Address);
        video.StartNote();
        video.FetchDetails(Note);

        video.Fail("The download was refused.");

        Assert.Equal((VideoState.Failed, "The download was refused."), (video.State, video.FailureReason));
        Assert.Null(video.NoteLocation);
        Assert.False(video.NoteIsFromThisImport);
    }

    [Fact]
    public void Submitting_a_failed_video_starts_it_over()
    {
        var video = Failed();

        video.Submit();

        Assert.Equal(VideoState.Importing, video.State);
        Assert.Null(video.FailureReason);
        Assert.IsType<VideoSubmittedEvent>(Assert.Single(video.TakeEvents()));
    }

    [Fact]
    public void Only_a_failed_video_starts_over_when_submitted()
    {
        Assert.Throws<DomainException>(() => Video.Create(Id, Address).Submit());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_video_whose_note_is_lost_starts_over(bool failed)
    {
        var video = failed ? Failed() : Video.Create(Id, Address);
        if (!failed)
        {
            video.FetchDetails(Note);
            video.TakeEvents();
        }

        video.SubmitForLostNote();

        Assert.Equal(VideoState.Importing, video.State);
        Assert.Null(video.NoteLocation);
        Assert.IsType<VideoSubmittedEvent>(Assert.Single(video.TakeEvents()));
    }

    [Fact]
    public void A_note_found_there_already_is_not_the_imports_own()
    {
        var video = Video.Create(Id, Address);

        video.FetchDetails(Note);

        Assert.Equal(Note, video.NoteLocation);
        Assert.False(video.NoteIsFromThisImport);
    }

    [Fact]
    public void A_note_that_could_not_be_made_leaves_none_of_the_imports_own()
    {
        var video = Video.Create(Id, Address);
        video.StartNote();

        video.AbandonNote();

        Assert.False(video.NoteIsFromThisImport);
    }

    [Fact]
    public void A_failed_video_takes_no_details()
    {
        Assert.Throws<DomainException>(() => Failed().FetchDetails(Note));
        Assert.Throws<DomainException>(() => Failed().StartNote());
        Assert.Throws<DomainException>(() => Failed().Fail("again"));
    }

    [Fact]
    public void A_failure_needs_a_reason()
    {
        Assert.Throws<DomainException>(() => Video.Create(Id, Address).Fail(" "));
    }
}
