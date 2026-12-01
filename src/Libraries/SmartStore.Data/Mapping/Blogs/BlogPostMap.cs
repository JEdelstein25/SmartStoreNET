using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Blogs;

namespace SmartStore.Data.Mapping.Blogs
{
    public partial class BlogPostMap : IEntityTypeConfiguration<BlogPost>
    {
        public void Configure(EntityTypeBuilder<BlogPost> builder)
        {
            builder.ToTable("BlogPost");
            builder.Property(x => x.Intro).IsMaxLength();
            builder.HasKey(bp => bp.Id);
            builder.Property(bp => bp.SectionBg).HasMaxLength(100);
            builder.Property(bp => bp.Title).IsRequired();
            builder.Property(bp => bp.Body).IsRequired().IsMaxLength();
            builder.Property(bp => bp.MetaKeywords).HasMaxLength(400);
            builder.Property(bp => bp.MetaTitle).HasMaxLength(400);
            builder.Property(bp => bp.MediaFileId).HasColumnName("MediaFileId");
            builder.Property(bp => bp.PreviewMediaFileId).HasColumnName("PreviewMediaFileId");

            builder.HasOne(bp => bp.Language)
                .WithMany()
                .HasForeignKey(bp => bp.LanguageId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(bp => bp.MediaFile)
                .WithMany()
                .HasForeignKey(bp => bp.MediaFileId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(bp => bp.PreviewMediaFile)
                .WithMany()
                .HasForeignKey(bp => bp.PreviewMediaFileId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.DisplayTagsInPreview).HasLegacyDefaultValue(false);
            builder.Property(x => x.IsPublished).HasLegacyDefaultValue(true);
            builder.Property(x => x.PreviewDisplayType).HasLegacyDefaultValue(0);
        }
    }
}