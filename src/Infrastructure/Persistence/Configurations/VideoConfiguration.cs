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
        builder.Property(video => video.State).HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.ComplexProperty(video => video.NoteLocation, location => location.Property(x => x.Value));
        builder.Property(video => video.FailureReason);

        // The database itself refuses to keep one Video twice.
        builder.HasIndex(video => new { video.ProviderVideoId.Provider, video.ProviderVideoId.Value }).IsUnique();
    }
}
