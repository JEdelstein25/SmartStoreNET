using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Media;

namespace SmartStore.Data.Mapping.Media
{
    public partial class MediaTrackMap : IEntityTypeConfiguration<MediaTrack>
    {
        public void Configure(EntityTypeBuilder<MediaTrack> builder)
        {
            builder.ToTable("MediaTrack");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.EntityId);
            builder.Property(x => x.EntityName).IsRequired().HasMaxLength(255);
            builder.Property(x => x.Property).HasMaxLength(255);
            builder.Property(x => x.Album).IsRequired().HasMaxLength(50);

            builder.HasOne(x => x.MediaFile)
                .WithMany(x => x.Tracks)
                .HasForeignKey(x => x.MediaFileId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(x => x.Album).HasDatabaseName("IX_Album");
        }
    }
}