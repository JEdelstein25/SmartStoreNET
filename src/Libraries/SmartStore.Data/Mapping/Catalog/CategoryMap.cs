using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class CategoryMap : IEntityTypeConfiguration<Category>
    {
        public void Configure(EntityTypeBuilder<Category> builder)
        {
            builder.ToTable("Category");
            builder.Property(x => x.DefaultViewMode).IsMaxLength();
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired().HasMaxLength(400);
            builder.Property(c => c.FullName).HasMaxLength(400);
            builder.Property(c => c.BottomDescription).IsMaxLength();
            builder.Property(c => c.ExternalLink).HasMaxLength(255).IsRequired(false);
            builder.Property(c => c.Description).IsMaxLength();
            builder.Property(c => c.MetaKeywords).HasMaxLength(400);
            builder.Property(c => c.MetaTitle).HasMaxLength(400);
            builder.Property(c => c.PageSizeOptions).HasMaxLength(200).IsRequired(false);
            builder.Property(c => c.Alias).HasMaxLength(100);
            builder.Property(c => c.BadgeText).HasMaxLength(400);
            builder.Property(c => c.MediaFileId).HasColumnName("MediaFileId");

            builder.HasOne(p => p.MediaFile)
                .WithMany()
                .HasForeignKey(p => p.MediaFileId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_dbo.Category_dbo.Picture_PictureId");

            builder.HasMany(d => d.RuleSets)
                .WithMany(rs => rs.Categories)
                .UsingJoinTable("RuleSet_Category_Mapping", "Category_Id", "RuleSetEntity_Id");

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.DisplayOrder, "IX_Category_DisplayOrder");
            builder.HasIndex(x => x.LimitedToStores, "IX_Category_LimitedToStores");
            builder.HasIndex(x => x.ParentCategoryId, "IX_Category_ParentCategoryId");
        }
    }
}
