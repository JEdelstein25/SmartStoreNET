using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Media;

namespace SmartStore.Data.Mapping.Media
{
    public partial class MediaFolderMap : IEntityTypeConfiguration<MediaFolder>
    {
        public void Configure(EntityTypeBuilder<MediaFolder> builder)
        {
            builder.ToTable("MediaFolder");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired().HasMaxLength(255);
            builder.Property(c => c.Slug).HasMaxLength(255);
            builder.Property(c => c.Metadata).IsMaxLength();
            builder.Property<string>("Discriminator").HasMaxLength(128);

            builder.HasOne(x => x.Parent)
                .WithMany(x => x.Children)
                .HasForeignKey(x => x.ParentId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction)
                .WithoutLegacyIndex();
        }
    }

    public partial class MediaAlbumMap : IEntityTypeConfiguration<MediaAlbum>
    {
        public void Configure(EntityTypeBuilder<MediaAlbum> builder)
        {
            builder.Property(c => c.ResKey).HasMaxLength(255);
        }
    }
}
