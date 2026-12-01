using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductBundleItemMap : IEntityTypeConfiguration<ProductBundleItem>
    {
        public void Configure(EntityTypeBuilder<ProductBundleItem> builder)
        {
            builder.ToTable("ProductBundleItem");
            builder.HasKey(pbi => pbi.Id);

            builder.Property(pbi => pbi.Discount).HasPrecision(18, 4).IsRequired(false);
            builder.Property(pbi => pbi.Name).HasMaxLength(400);
            builder.Property(pbi => pbi.ShortDescription).IsMaxLength();

            builder.HasOne(pbi => pbi.Product)
                .WithMany()
                .HasForeignKey(pbi => pbi.ProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);        // SQL Server does not support multiple cascade deletes

            builder.HasOne(pbi => pbi.BundleProduct)
                .WithMany(p => p.ProductBundleItems)
                .HasForeignKey(pbi => pbi.BundleProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.BundleProductId, "IX_ProductBundleItem_BundleProductId");
            builder.HasIndex(x => x.ProductId, "IX_ProductBundleItem_ProductId");
        }
    }
}
