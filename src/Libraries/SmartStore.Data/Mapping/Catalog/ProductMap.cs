using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductMap : IEntityTypeConfiguration<Product>
    {
        public void Configure(EntityTypeBuilder<Product> builder)
        {
            builder.ToTable("Product");
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Name).IsRequired().HasMaxLength(400);
            builder.Property(p => p.MetaKeywords).HasMaxLength(400);
            builder.Property(p => p.MetaTitle).HasMaxLength(400);
            builder.Property(p => p.FullDescription).IsMaxLength();

            builder.Property(p => p.Sku).HasMaxLength(400);
            builder.Property(p => p.ManufacturerPartNumber).HasMaxLength(400);
            builder.Property(p => p.Gtin).HasMaxLength(400);
            builder.Property(p => p.AdditionalShippingCharge).HasPrecision(18, 4);
            builder.Property(p => p.Price).HasPrecision(18, 4);
            builder.Property(p => p.OldPrice).HasPrecision(18, 4);
            builder.Property(p => p.ProductCost).HasPrecision(18, 4);
            builder.Property(p => p.SpecialPrice).HasPrecision(18, 4);
            builder.Property(p => p.MinimumCustomerEnteredPrice).HasPrecision(18, 4);
            builder.Property(p => p.MaximumCustomerEnteredPrice).HasPrecision(18, 4);
            builder.Property(p => p.Weight).HasPrecision(18, 4);
            builder.Property(p => p.Length).HasPrecision(18, 4);
            builder.Property(p => p.Width).HasPrecision(18, 4);
            builder.Property(p => p.Height).HasPrecision(18, 4);
            builder.Property(p => p.LowestAttributeCombinationPrice).HasPrecision(18, 4);
            builder.Property(p => p.RequiredProductIds).HasMaxLength(1000);
            builder.Property(p => p.AllowedQuantities).HasMaxLength(1000);
            builder.Property(p => p.CustomsTariffNumber).HasMaxLength(30);
            builder.Property(p => p.SystemName).HasMaxLength(400);

            builder.HasOne(p => p.DeliveryTime)
                .WithMany()
                .HasForeignKey(p => p.DeliveryTimeId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(p => p.QuantityUnit)
                .WithMany()
                .HasForeignKey(p => p.QuantityUnitId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(p => p.SampleDownload)
                .WithMany()
                .HasForeignKey(p => p.SampleDownloadId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(p => p.CountryOfOrigin)
                .WithMany()
                .HasForeignKey(p => p.CountryOfOriginId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Ignore(p => p.ProductType);
            builder.Ignore(p => p.ProductTypeLabelHint);
            builder.Ignore(p => p.BackorderMode);
            builder.Ignore(p => p.DownloadActivationType);
            builder.Ignore(p => p.GiftCardType);
            builder.Ignore(p => p.LowStockActivity);
            builder.Ignore(p => p.ManageInventoryMethod);
            builder.Ignore(p => p.RecurringCyclePeriod);
            builder.Ignore(p => p.MergedDataIgnore);
            builder.Ignore(p => p.MergedDataValues);

            builder.Property(p => p.BasePriceMeasureUnit).HasMaxLength(50);
            builder.Property(p => p.BasePriceAmount).HasPrecision(18, 4).IsRequired(false);
            builder.Ignore(p => p.BasePriceHasValue);

            builder.Property(p => p.BundleTitleText).HasMaxLength(400);

            builder.HasMany(p => p.ProductTags)
                .WithMany(pt => pt.Products)
                .UsingJoinTable("Product_ProductTag_Mapping", "Product_Id", "ProductTag_Id");

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.LimitedToStores, "IX_Product_LimitedToStores");
            builder.HasIndex(x => x.Name, "IX_Product_Name");
            builder.HasIndex(x => x.ParentGroupedProductId, "IX_Product_ParentGroupedProductId");
            builder.HasIndex(x => new { x.Price, x.AvailableStartDateTimeUtc, x.AvailableEndDateTimeUtc, x.Published, x.Deleted }, "IX_Product_PriceDatesEtc");
            builder.HasIndex(x => x.Published, "IX_Product_Published");
            builder.HasIndex(x => x.ShowOnHomePage, "IX_Product_ShowOnHomepage");
            builder.HasIndex(x => x.Sku, "IX_Product_Sku");
            // The legacy schema still has this column and index.
#pragma warning disable CS0618
            builder.HasIndex(x => x.VisibleIndividually, "IX_Product_VisibleIndividually");
#pragma warning restore CS0618
            builder.HasIndex(x => new { x.Published, x.Id, x.Visibility, x.Deleted, x.IsSystemProduct, x.AvailableStartDateTimeUtc, x.AvailableEndDateTimeUtc }, "IX_SeekExport1").IncludeColumns(x => new { x.UpdatedOnUtc });

            // Defaults of the 4.2 schema.
            builder.Property(x => x.IsSystemProduct).HasLegacyDefaultValue(false);
            builder.Property(x => x.HasPreviewPicture).HasLegacyDefaultValue(false);
            builder.Property(x => x.Visibility).HasLegacyDefaultValue(0);
            builder.Property(x => x.Condition).HasLegacyDefaultValue(0);
            builder.Property(x => x.AttributeChoiceBehaviour).HasLegacyDefaultValue(0);
        }
    }
}