using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Media;

namespace SmartStore.Data.Mapping.Media
{
    public partial class MediaFileMap : IEntityTypeConfiguration<MediaFile>
    {
        public void Configure(EntityTypeBuilder<MediaFile> builder)
        {
            builder.ToTable("MediaFile");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Name).HasMaxLength(300).HasColumnName("Name");
            builder.Property(x => x.Extension).HasMaxLength(50);
            builder.Property(x => x.MimeType).IsRequired().HasMaxLength(100);
            builder.Property(x => x.MediaType).IsRequired().HasMaxLength(20);
            builder.Property(x => x.Alt).HasMaxLength(400);
            builder.Property(x => x.Title).HasMaxLength(400);
            builder.Property(x => x.Metadata).IsMaxLength();

            builder.HasOne(x => x.Folder)
                .WithMany(x => x.Files)
                .HasForeignKey(x => x.FolderId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction)
                .WithoutLegacyIndex();

            builder.HasOne(x => x.MediaStorage)
                .WithMany()
                .HasForeignKey(x => x.MediaStorageId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_dbo.Picture_dbo.MediaStorage_MediaStorageId");

            builder.HasMany(x => x.Tags)
                .WithMany(t => t.MediaFiles)
                .UsingJoinTable("MediaFile_Tag_Mapping", "MediaFile_Id", "MediaTag_Id");

            builder.HasMany(x => x.Tracks)
                .WithOne(x => x.MediaFile)
                .HasForeignKey(x => x.MediaFileId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade)
                .WithoutLegacyIndex();

            // Defaults of the 4.2 schema.
            builder.Property(x => x.MediaType).HasLegacyDefaultValue("");
            builder.Property(x => x.Size).HasLegacyDefaultValue(0);
            builder.Property(x => x.CreatedOnUtc).HasLegacyDefaultValue(new DateTime(1900, 1, 1));
            builder.Property(x => x.Deleted).HasLegacyDefaultValue(false);
            builder.Property(x => x.Hidden).HasLegacyDefaultValue(false);
            builder.Property(x => x.Version).HasLegacyDefaultValue(0);
        }
    }
}