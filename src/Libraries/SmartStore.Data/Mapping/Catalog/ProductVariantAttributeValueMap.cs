using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductVariantAttributeValueMap : IEntityTypeConfiguration<ProductVariantAttributeValue>
    {
        public void Configure(EntityTypeBuilder<ProductVariantAttributeValue> builder)
        {
            builder.ToTable("ProductVariantAttributeValue");
            builder.HasKey(pvav => pvav.Id);
            builder.Property(pvav => pvav.Alias).HasMaxLength(100);
            builder.Property(pvav => pvav.Name);
            builder.Property(pvav => pvav.Color).HasMaxLength(100);
            builder.Property(pvav => pvav.MediaFileId).HasColumnName("MediaFileId");
            builder.Property(pvav => pvav.PriceAdjustment).HasPrecision(18, 4);
            builder.Property(pvav => pvav.WeightAdjustment).HasPrecision(18, 4);

            builder.Ignore(pvav => pvav.ValueType);

            builder.HasOne(pvav => pvav.ProductVariantAttribute)
                .WithMany(pva => pva.ProductVariantAttributeValues)
                .HasForeignKey(pvav => pvav.ProductVariantAttributeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade)
                .WithoutLegacyIndex();

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.ProductVariantAttributeId, "IX_ProductVariantAttributeValue_ProductVariantAttributeId");
        }
    }
}