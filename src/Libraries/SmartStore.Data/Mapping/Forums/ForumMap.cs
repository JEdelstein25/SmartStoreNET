using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Forums;

namespace SmartStore.Data.Mapping.Forums
{
    public partial class ForumMap : IEntityTypeConfiguration<Forum>
    {
        public void Configure(EntityTypeBuilder<Forum> builder)
        {
            builder.ToTable("Forums_Forum");
            builder.HasKey(f => f.Id);
            builder.Property(f => f.Name).IsRequired().HasMaxLength(200);
            builder.Property(f => f.Description).IsMaxLength();

            builder.HasOne(f => f.ForumGroup)
                .WithMany(fg => fg.Forums)
                .HasForeignKey(f => f.ForumGroupId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade)
                .WithoutLegacyIndex();

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.DisplayOrder, "IX_Forums_Forum_DisplayOrder");
            builder.HasIndex(x => x.ForumGroupId, "IX_Forums_Forum_ForumGroupId");
        }
    }
}
