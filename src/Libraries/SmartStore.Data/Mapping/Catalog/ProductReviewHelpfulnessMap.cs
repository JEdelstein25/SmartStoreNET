using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductReviewHelpfulnessMap : IEntityTypeConfiguration<ProductReviewHelpfulness>
    {
        public void Configure(EntityTypeBuilder<ProductReviewHelpfulness> builder)
        {
            builder.ToTable("ProductReviewHelpfulness");
            //commented because it's already configured by CustomerContentMap class
            //builder.HasKey(pr => pr.Id);

            builder.HasOne(prh => prh.ProductReview)
                .WithMany(pr => pr.ProductReviewHelpfulnessEntries)
                .HasForeignKey(prh => prh.ProductReviewId)
                .IsRequired()
                // The 4.2 database has NO ACTION, although the EF6 map asked for cascade.
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}