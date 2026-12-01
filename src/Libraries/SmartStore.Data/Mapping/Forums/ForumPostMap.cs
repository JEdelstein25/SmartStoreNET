using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Forums;

namespace SmartStore.Data.Mapping.Forums
{
    public partial class ForumPostMap : IEntityTypeConfiguration<ForumPost>
    {
        public void Configure(EntityTypeBuilder<ForumPost> builder)
        {
            builder.ToTable("Forums_Post");
            builder.HasKey(fp => fp.Id);
            builder.Property(fp => fp.Text).IsRequired().IsMaxLength();
            builder.Property(fp => fp.IPAddress).HasMaxLength(100);

            builder.HasOne(fp => fp.ForumTopic)
                .WithMany()
                .HasForeignKey(fp => fp.TopicId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(fp => fp.Customer)
               .WithMany(c => c.ForumPosts)
               .HasForeignKey(fp => fp.CustomerId)
               .IsRequired()
               .OnDelete(DeleteBehavior.NoAction);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.CustomerId, "IX_Forums_Post_CustomerId");
            builder.HasIndex(x => x.TopicId, "IX_Forums_Post_TopicId");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.Published).HasLegacyDefaultValue(true);
        }
    }
}
