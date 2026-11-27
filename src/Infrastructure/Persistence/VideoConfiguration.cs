using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Videomatic.Domain.Videos;

namespace Videomatic.Infrastructure.Persistence;

internal sealed class VideoConfiguration : IEntityTypeConfiguration<Video>
{
    private const int EnumNameLength = 20;

    public void Configure(EntityTypeBuilder<Video> builder)
    {
        builder.HasKey(video => video.Id);
        builder.Property(video => video.Id)
            .HasConversion(id => id.Value, value => new VideoId(value))
            .ValueGeneratedOnAdd();
        builder.ComplexProperty(video => video.ProviderVideoId, id =>
        {
            id.Property(x => x.Provider).HasConversion<string>().HasMaxLength(EnumNameLength);
            id.Property(x => x.Value);
        });
        builder.Property(video => video.Address);
        builder.Property(video => video.State).HasConversion<string>().HasMaxLength(EnumNameLength);

        // The database itself refuses to keep one Video twice.
        builder.HasIndex(video => new { video.ProviderVideoId.Provider, video.ProviderVideoId.Value }).IsUnique();
    }
}
