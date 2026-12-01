using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class SpecificationAttributeOptionMap : IEntityTypeConfiguration<SpecificationAttributeOption>
    {
        public void Configure(EntityTypeBuilder<SpecificationAttributeOption> builder)
        {
            builder.ToTable("SpecificationAttributeOption");
            builder.HasKey(sao => sao.Id);
            builder.Property(sao => sao.Name).IsRequired();
            builder.Property(sao => sao.Alias).HasMaxLength(30);
            builder.Property(sao => sao.Color).HasMaxLength(100);
            builder.Property(sao => sao.MediaFileId).HasColumnName("MediaFileId");

            builder.Property(soa => soa.NumberValue).HasPrecision(18, 4);

            builder.HasOne(sao => sao.SpecificationAttribute)
                .WithMany(sa => sa.SpecificationAttributeOptions)
                .HasForeignKey(sao => sao.SpecificationAttributeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.MediaFileId).HasLegacyDefaultValue(0);
        }
    }
}