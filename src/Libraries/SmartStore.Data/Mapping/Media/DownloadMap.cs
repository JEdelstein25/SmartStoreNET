using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Media;

namespace SmartStore.Data.Mapping.Media
{
    public partial class DownloadMap : IEntityTypeConfiguration<Download>
    {
        public void Configure(EntityTypeBuilder<Download> builder)
        {
            builder.ToTable("Download");
            builder.Property(x => x.Changelog).IsMaxLength();
            builder.HasKey(p => p.Id);

            builder.HasOne(x => x.MediaFile)
                .WithMany()
                .HasForeignKey(x => x.MediaFileId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Property(x => x.EntityName).IsRequired();

            // Columns the 4.2 schema still has from earlier versions; nothing reads them.
            builder.Property<string>("ContentType");
            builder.Property<string>("Filename");
            builder.Property<string>("Extension");
            builder.HasOne<MediaStorage>()
                .WithMany()
                .HasForeignKey("MediaStorageId")
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.EntityId).HasLegacyDefaultValue(0);
            builder.Property(x => x.EntityName).HasLegacyDefaultValue("");
        }
    }
}