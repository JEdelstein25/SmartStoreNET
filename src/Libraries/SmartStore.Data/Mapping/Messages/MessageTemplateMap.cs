using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Messages;

namespace SmartStore.Data.Mapping.Messages
{
    public partial class MessageTemplateMap : IEntityTypeConfiguration<MessageTemplate>
    {
        public void Configure(EntityTypeBuilder<MessageTemplate> builder)
        {
            builder.ToTable("MessageTemplate");
            builder.HasKey(mt => mt.Id);

            builder.Property(mt => mt.Name).IsRequired().HasMaxLength(200);
            builder.Property(mt => mt.Body).IsMaxLength();
            builder.Property(mt => mt.BccEmailAddresses).HasMaxLength(200);
            builder.Property(mt => mt.Subject).HasMaxLength(1000);
            builder.Property(mt => mt.EmailAccountId).IsRequired();

            // Defaults of the 4.2 schema.
            builder.Property(x => x.To).HasLegacyDefaultValue(" ");
        }
    }
}