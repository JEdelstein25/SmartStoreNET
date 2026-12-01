using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.News;

namespace SmartStore.Data.Mapping.News
{
    public partial class NewsItemMap : IEntityTypeConfiguration<NewsItem>
    {
        public void Configure(EntityTypeBuilder<NewsItem> builder)
        {
            builder.ToTable("News");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Title).IsRequired();
            builder.Property(x => x.Short).IsRequired();
            builder.Property(x => x.Full).IsRequired().IsMaxLength();
            builder.Property(x => x.MetaKeywords).HasMaxLength(400);
            builder.Property(x => x.MetaTitle).HasMaxLength(400);
            builder.Property(x => x.MediaFileId).HasColumnName("MediaFileId");
            builder.Property(x => x.PreviewMediaFileId).HasColumnName("PreviewMediaFileId");

            builder.HasOne(x => x.Language)
                .WithMany()
                .HasForeignKey(x => x.LanguageId)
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
        }
    }
}