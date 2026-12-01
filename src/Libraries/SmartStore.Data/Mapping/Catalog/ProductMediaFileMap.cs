using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ProductMediaFileMap : IEntityTypeConfiguration<ProductMediaFile>
    {
        public void Configure(EntityTypeBuilder<ProductMediaFile> builder)
        {
            builder.ToTable("Product_MediaFile_Mapping");
            builder.HasKey(pp => pp.Id);
            builder.Property(pp => pp.MediaFileId).HasColumnName("MediaFileId");

            builder.HasOne(pp => pp.MediaFile)
                .WithMany(p => p.ProductMediaFiles)
                .HasForeignKey(pp => pp.MediaFileId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_dbo.Product_Picture_Mapping_dbo.Picture_PictureId")
                .WithoutLegacyIndex();

            builder.HasOne(pp => pp.Product)
                .WithMany(p => p.ProductPictures)
                .HasForeignKey(pp => pp.ProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_dbo.Product_Picture_Mapping_dbo.Product_ProductId");

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.MediaFileId, "IX_PictureId");
        }
    }
}