using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductVariantAttributeCombinationMap : IEntityTypeConfiguration<ProductVariantAttributeCombination>
    {
        public void Configure(EntityTypeBuilder<ProductVariantAttributeCombination> builder)
        {
            builder.ToTable("ProductVariantAttributeCombination");
            builder.Property(x => x.AttributesXml).IsMaxLength();
            builder.HasKey(pvac => pvac.Id);

            builder.Property(pvac => pvac.Sku).HasMaxLength(400);
            builder.Property(pvac => pvac.ManufacturerPartNumber).HasMaxLength(400);
            builder.Property(pvac => pvac.Gtin).HasMaxLength(400);
            builder.Property(pvac => pvac.Price).HasPrecision(18, 4);
            builder.Property(pvac => pvac.AssignedMediaFileIds).HasMaxLength(1000).HasColumnName("AssignedMediaFileIds");
            builder.Property(pvac => pvac.Length).HasPrecision(18, 4);
            builder.Property(pvac => pvac.Width).HasPrecision(18, 4);
            builder.Property(pvac => pvac.Height).HasPrecision(18, 4);
            builder.Property(pvac => pvac.BasePriceAmount).HasPrecision(18, 4);

            builder.HasOne(pvac => pvac.Product)
                .WithMany(pvac => pvac.ProductVariantAttributeCombinations)
                .HasForeignKey(pvac => pvac.ProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(pvac => pvac.DeliveryTime)
                .WithMany()
                .HasForeignKey(pvac => pvac.DeliveryTimeId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(pvac => pvac.QuantityUnit)
                .WithMany()
                .HasForeignKey(pvac => pvac.QuantityUnitId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);


            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.Sku, "IX_ProductVariantAttributeCombination_SKU");
        }
    }
}