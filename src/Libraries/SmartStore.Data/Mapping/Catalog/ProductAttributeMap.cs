using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductAttributeMap : IEntityTypeConfiguration<ProductAttribute>
    {
        public void Configure(EntityTypeBuilder<ProductAttribute> builder)
        {
            builder.ToTable("ProductAttribute");
            builder.HasKey(pa => pa.Id);
            builder.Property(pa => pa.Alias).HasMaxLength(100);
            builder.Property(pa => pa.Name).IsRequired();
            builder.Property(pa => pa.ExportMappings).IsMaxLength();

            // Defaults of the 4.2 schema.
            builder.Property(x => x.IndexOptionNames).HasLegacyDefaultValue(false);
        }
    }
}