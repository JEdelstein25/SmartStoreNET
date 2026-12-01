using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Cms;

namespace SmartStore.Data.Mapping.Cms
{
    /// <summary>
    /// MenuItemRecord is mapped by its data annotations; this adds what the 4.2 schema has beyond them.
    /// </summary>
    public class MenuItemRecordMap : IEntityTypeConfiguration<MenuItemRecord>
    {
        public void Configure(EntityTypeBuilder<MenuItemRecord> builder)
        {
            builder.ToTable("MenuItemRecord");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.LimitedToStores).HasLegacyDefaultValue(false);
            builder.Property(x => x.SubjectToAcl).HasLegacyDefaultValue(false);
        }
    }
}
