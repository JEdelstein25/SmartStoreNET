using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductAttributeOptionsSetMap : IEntityTypeConfiguration<ProductAttributeOptionsSet>
    {
        public void Configure(EntityTypeBuilder<ProductAttributeOptionsSet> builder)
        {
            builder.ToTable("ProductAttributeOptionsSet");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Name).HasMaxLength(400);

            builder.HasOne(x => x.ProductAttribute)
                .WithMany(x => x.ProductAttributeOptionsSets)
                .HasForeignKey(x => x.ProductAttributeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
