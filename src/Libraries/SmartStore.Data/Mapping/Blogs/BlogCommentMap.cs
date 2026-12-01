using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Blogs;

namespace SmartStore.Data.Mapping.Blogs
{
    public partial class BlogCommentMap : IEntityTypeConfiguration<BlogComment>
    {
        public void Configure(EntityTypeBuilder<BlogComment> builder)
        {
            builder.ToTable("BlogComment");
            //commented because it's already configured by CustomerContentMap class
            //builder.HasKey(pr => pr.Id);

            builder.Property(bc => bc.CommentText).IsMaxLength();
            builder.HasOne(bc => bc.BlogPost)
                .WithMany(bp => bp.BlogComments)
                .HasForeignKey(bc => bc.BlogPostId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.BlogPostId, "IX_BlogComment_BlogPostId");
        }
    }
}