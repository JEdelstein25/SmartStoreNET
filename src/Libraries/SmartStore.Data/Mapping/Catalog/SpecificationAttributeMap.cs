using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class SpecificationAttributeMap : IEntityTypeConfiguration<SpecificationAttribute>
    {
        public void Configure(EntityTypeBuilder<SpecificationAttribute> builder)
        {
            builder.ToTable("SpecificationAttribute");
            builder.HasKey(sa => sa.Id);
            builder.Property(sa => sa.Name).IsRequired();
            builder.Property(sa => sa.Alias).HasMaxLength(30);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.IndexOptionNames).HasLegacyDefaultValue(false);
        }
    }
}