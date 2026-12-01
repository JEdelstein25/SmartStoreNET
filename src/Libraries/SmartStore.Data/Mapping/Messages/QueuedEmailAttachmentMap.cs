using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Messages;

namespace SmartStore.Data.Mapping.Messages
{
    public class QueuedEmailAttachmentMap : IEntityTypeConfiguration<QueuedEmailAttachment>
    {
        public void Configure(EntityTypeBuilder<QueuedEmailAttachment> builder)
        {
            builder.ToTable("QueuedEmailAttachment");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Path).IsRequired(false).HasMaxLength(1000);

            builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
            builder.Property(x => x.MimeType).IsRequired().HasMaxLength(200);

            builder.HasOne(x => x.QueuedEmail)
                .WithMany(qe => qe.Attachments)
                .HasForeignKey(x => x.QueuedEmailId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.MediaFile)
                .WithMany()
                .HasForeignKey(x => x.MediaFileId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.MediaStorage)
                .WithMany()
                .HasForeignKey(x => x.MediaStorageId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);

            // Columns the 4.2 schema still has from earlier versions; nothing reads them.
            builder.Property<byte[]>("Data");
            builder.HasOne<Download>()
                .WithMany()
                .HasForeignKey("FileId")
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
