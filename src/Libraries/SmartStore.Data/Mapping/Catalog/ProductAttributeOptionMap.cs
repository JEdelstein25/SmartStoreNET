using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductAttributeOptionMap : IEntityTypeConfiguration<ProductAttributeOption>
    {
        public void Configure(EntityTypeBuilder<ProductAttributeOption> builder)
        {
            builder.ToTable("ProductAttributeOption");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Name).HasMaxLength(4000);
            builder.Property(x => x.Alias).HasMaxLength(100);
            builder.Property(x => x.Color).HasMaxLength(100);
            builder.Property(x => x.MediaFileId).HasColumnName("MediaFileId");

            builder.Property(x => x.PriceAdjustment).HasPrecision(18, 4);
            builder.Property(x => x.WeightAdjustment).HasPrecision(18, 4);

            builder.Ignore(x => x.ValueType);

            builder.HasOne(x => x.ProductAttributeOptionsSet)
                .WithMany(x => x.ProductAttributeOptions)
                .HasForeignKey(x => x.ProductAttributeOptionsSetId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
