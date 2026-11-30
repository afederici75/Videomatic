using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable(TableName);
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).ValueGeneratedOnAdd();
        builder.Property(message => message.Type);
        builder.Property(message => message.Data);
        builder.Property(message => message.TraceParent);
        builder.Property(message => message.Status).HasConversion<string>().HasMaxLength(StatusNameLength);
        builder.Property(message => message.AttemptCount);
        builder.Property(message => message.Error);
        builder.Property(message => message.ProcessedTimestamp);
    }

    private const string TableName = "OutboxMessages";
    private const int StatusNameLength = 20;
}
