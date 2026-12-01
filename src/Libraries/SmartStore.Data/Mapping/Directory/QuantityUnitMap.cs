using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Directory;

namespace SmartStore.Data.Mapping.Directory
{
    public partial class QuantityUnitMap : IEntityTypeConfiguration<QuantityUnit>
    {
        public void Configure(EntityTypeBuilder<QuantityUnit> builder)
        {
            builder.ToTable("QuantityUnit");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired().HasMaxLength(50);
            builder.Property(c => c.NamePlural).IsRequired().HasMaxLength(50);
            builder.Property(c => c.Description).HasMaxLength(50);
            builder.Property(c => c.DisplayLocale).HasMaxLength(50);
            builder.Property(c => c.DisplayOrder);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.NamePlural).HasLegacyDefaultValue("");
        }
    }
}