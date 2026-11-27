using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Videomatic.Infrastructure.Persistence.Configurations;

internal sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    /// <summary>The column holding the trace a Job was queued under, which is no part of the domain.</summary>
    public const string TraceParent = "TraceParent";

    private const int EnumNameLength = 20;
    private const string OneRunningPerLane = "\"State\" = 'Running'";

    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.HasKey(job => job.Id);
        builder.Property(job => job.Id).ValueGeneratedOnAdd();
        builder.Property(job => job.VideoId);
        builder.HasOne<Video>().WithMany().HasForeignKey(job => job.VideoId);
        builder.Property(job => job.Command);
        builder.Property(job => job.Data);
        builder.Property(job => job.Lane).HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(job => job.State).HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(job => job.Attempts);
        builder.Property(job => job.NotBefore);
        // A worker that lost its lease cannot save anything.
        builder.Property(job => job.LeaseToken).IsConcurrencyToken();
        builder.Property(job => job.LeaseUntil);
        builder.Property(job => job.StartedOn);
        builder.Property(job => job.Duration);
        builder.Property(job => job.LastError);
        builder.Property<string?>(TraceParent);

        // A repeated event cannot queue the same work twice.
        builder.HasIndex(job => new { job.VideoId, job.Command }).IsUnique();
        // The database itself refuses a second Running Job in a lane.
        builder.HasIndex(job => job.Lane).IsUnique().HasFilter(OneRunningPerLane);
    }
}
