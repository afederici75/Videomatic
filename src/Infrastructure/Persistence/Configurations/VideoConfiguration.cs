using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Videomatic.Domain.Videos.ValueObjects;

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
        builder.Property(video => video.Address);
        // Two submissions of a Failed Video cannot both start it over.
        builder.Property(video => video.State).HasConversion<string>().HasMaxLength(EnumNameLength)
            .IsConcurrencyToken();
        builder.Property(video => video.NoteLocation)
            .HasConversion(location => location!.Value, value => new NoteLocation(value));
        builder.Property(video => video.NoteIsFromThisImport);
        builder.Property(video => video.FailureReason);

        // The database itself refuses to keep one Video twice.
        builder.HasIndex(video => new { video.ProviderVideoId.Provider, video.ProviderVideoId.Value }).IsUnique();
    }
}
