using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductBundleItemAttributeFilterMap : IEntityTypeConfiguration<ProductBundleItemAttributeFilter>
    {
        public void Configure(EntityTypeBuilder<ProductBundleItemAttributeFilter> builder)
        {
            builder.ToTable("ProductBundleItemAttributeFilter");
            builder.HasKey(biaf => biaf.Id);

            builder.HasOne(biaf => biaf.BundleItem)
                .WithMany(pbi => pbi.AttributeFilters)
                .HasForeignKey(biaf => biaf.BundleItemId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.BundleItemId, "IX_ProductBundleItemAttributeFilter_BundleItemId");
        }
    }
}
