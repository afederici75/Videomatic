using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Videomatic.Infrastructure.Persistence.Configurations;

internal sealed class VideoConfiguration : IEntityTypeConfiguration<Video>
{
    private const int EnumNameLength = 20;

    public void Configure(EntityTypeBuilder<Video> builder)
    {
        builder.HasKey(video => video.Id);
        builder.Property(video => video.Id).ValueGeneratedOnAdd();
        builder.ComplexProperty(video => video.ProviderVideoId, id =>
        {
            id.Property(x => x.Provider).HasConversion<string>().HasMaxLength(EnumNameLength);
            id.Property(x => x.Value);
        });
        // A save is refused if the state in the database is not the one loaded, so that work which finishes
        // after a Delete cannot undo it.
        builder.Property(video => video.State).HasConversion<string>().HasMaxLength(EnumNameLength)
            .IsConcurrencyToken();
        builder.ComplexProperty(video => video.NoteLocation, location => location.Property(x => x.Value));
        builder.ComplexProperty(video => video.Details, details =>
        {
            details.Property(x => x.Title);
            details.Property(x => x.Channel);
            details.Property(x => x.Uploaded);
            details.Property(x => x.Duration);
        });
        builder.Property(video => video.FailureReason);
        // A Job goes with its Video: loaded with it, and removed once the Video drops it.
        builder.HasMany(video => video.Jobs).WithOne().HasForeignKey(JobConfiguration.VideoIdProperty).IsRequired();
        builder.Navigation(video => video.Jobs).AutoInclude();

        // The database itself refuses to keep one Video twice.
        builder.HasIndex(video => new { video.ProviderVideoId.Provider, video.ProviderVideoId.Value }).IsUnique();
    }
}
