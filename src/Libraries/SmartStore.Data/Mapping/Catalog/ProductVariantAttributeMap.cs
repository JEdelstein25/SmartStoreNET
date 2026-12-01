using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductVariantAttributeMap : IEntityTypeConfiguration<ProductVariantAttribute>
    {
        public void Configure(EntityTypeBuilder<ProductVariantAttribute> builder)
        {
            builder.ToTable("Product_ProductAttribute_Mapping");
            builder.HasKey(pva => pva.Id);
            builder.Ignore(pva => pva.AttributeControlType);

            builder.HasOne(pva => pva.Product)
                .WithMany(pva => pva.ProductVariantAttributes)
                .HasForeignKey(pva => pva.ProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade)
                .WithoutLegacyIndex();

            builder.HasOne(pva => pva.ProductAttribute)
                .WithMany()
                .HasForeignKey(pva => pva.ProductAttributeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.ProductId, "IX_Product_ProductAttribute_Mapping_ProductId");
        }
    }
}