using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductReviewMap : IEntityTypeConfiguration<ProductReview>
    {
        public void Configure(EntityTypeBuilder<ProductReview> builder)
        {
            builder.ToTable("ProductReview");
            //commented because it's already configured by CustomerContentMap class
            //builder.HasKey(pr => pr.Id);
            builder.Property(m => m.ReviewText).IsMaxLength();
            builder.HasOne(pr => pr.Product)
                .WithMany(p => p.ProductReviews)
                .HasForeignKey(pr => pr.ProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.ProductId, "IX_ProductReview_ProductId");
        }
    }
}