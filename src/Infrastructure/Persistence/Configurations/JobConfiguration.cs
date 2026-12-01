using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Videomatic.Infrastructure.Persistence.Configurations;

internal sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    /// <summary>The column naming a Job's Video, which the Job itself has no need to know.</summary>
    public const string VideoIdProperty = "VideoId";

    private const string TableName = "Jobs";
    private const int EnumNameLength = 20;
    private const string RunningOnly = $"\"{nameof(Job.State)}\" = '{nameof(JobState.Running)}'";

    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.ToTable(TableName);
        builder.HasKey(job => job.Id);
        builder.Property(job => job.Id).ValueGeneratedOnAdd();
        builder.Property<VideoId>(VideoIdProperty);
        builder.Property(job => job.Kind).HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(job => job.State).HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(job => job.Attempts);
        builder.Property(job => job.EarliestStart);
        builder.Property(job => job.LeaseUntil);
        builder.Property(job => job.StartedOn);
        builder.Property(job => job.Duration);
        builder.ComplexProperty(job => job.Progress, progress =>
        {
            progress.Property(x => x.Percent);
            progress.Property(x => x.Message);
        });
        builder.Property(job => job.LastError);
        builder.Property(job => job.TraceParent);

        // A Video has at most one Job of each kind.
        builder.HasIndex(VideoIdProperty, nameof(Job.Kind)).IsUnique();
        // The database itself refuses a second Running Job of one kind, as each kind runs one at a time.
        builder.HasIndex(job => job.Kind).IsUnique().HasFilter(RunningOnly);
    }
}
