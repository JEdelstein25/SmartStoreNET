using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.News;

namespace SmartStore.Data.Mapping.News
{
    public partial class NewsCommentMap : IEntityTypeConfiguration<NewsComment>
    {
        public void Configure(EntityTypeBuilder<NewsComment> builder)
        {
            builder.ToTable("NewsComment");
            //commented because it's already configured by CustomerContentMap class
            //builder.HasKey(pr => pr.Id);
            builder.Property(nc => nc.CommentText).IsMaxLength();
            builder.HasOne(nc => nc.NewsItem)
                .WithMany(n => n.NewsComments)
                .HasForeignKey(nc => nc.NewsItemId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.NewsItemId, "IX_NewsComment_NewsItemId");
        }
    }
}