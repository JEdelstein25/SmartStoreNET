using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Messages;

namespace SmartStore.Data.Mapping.Messages
{
    public partial class CampaignMap : IEntityTypeConfiguration<Campaign>
    {
        public void Configure(EntityTypeBuilder<Campaign> builder)
        {
            builder.ToTable("Campaign");
            builder.HasKey(ea => ea.Id);

            builder.Property(ea => ea.Name).IsRequired();
            builder.Property(ea => ea.Subject).IsRequired();
            builder.Property(ea => ea.Body).IsRequired().IsMaxLength();

            // Defaults of the 4.2 schema.
            builder.Property(x => x.SubjectToAcl).HasLegacyDefaultValue(false);
        }
    }
}