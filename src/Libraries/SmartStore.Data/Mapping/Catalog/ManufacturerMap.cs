using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ManufacturerMap : IEntityTypeConfiguration<Manufacturer>
    {
        public void Configure(EntityTypeBuilder<Manufacturer> builder)
        {
            builder.ToTable("Manufacturer");
            builder.HasKey(m => m.Id);
            builder.Property(m => m.Name).IsRequired().HasMaxLength(400);
            builder.Property(m => m.Description).IsMaxLength();
            builder.Property(c => c.BottomDescription).IsMaxLength();
            builder.Property(m => m.MetaKeywords).HasMaxLength(400);
            builder.Property(m => m.MetaTitle).HasMaxLength(400);
            builder.Property(m => m.PageSizeOptions).HasMaxLength(200).IsRequired(false);
            builder.Property(m => m.MediaFileId).HasColumnName("MediaFileId");

            builder.HasOne(p => p.MediaFile)
                .WithMany()
                .HasForeignKey(p => p.MediaFileId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_dbo.Manufacturer_dbo.Picture_PictureId");

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.DisplayOrder, "IX_Manufacturer_DisplayOrder");
            builder.HasIndex(x => x.LimitedToStores, "IX_Manufacturer_LimitedToStores");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.SubjectToAcl).HasLegacyDefaultValue(false);
        }
    }
}