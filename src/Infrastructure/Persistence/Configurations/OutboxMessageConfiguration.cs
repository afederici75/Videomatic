using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Videomatic.Infrastructure.Outbox;

namespace Videomatic.Infrastructure.Persistence.Configurations;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable(TableName);
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).ValueGeneratedOnAdd();
        builder.Property(message => message.Type);
        builder.Property(message => message.Data);
    }

    private const string TableName = "OutboxMessages";
}
