using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class ManufacturerTemplateMap : IEntityTypeConfiguration<ManufacturerTemplate>
    {
        public void Configure(EntityTypeBuilder<ManufacturerTemplate> builder)
        {
            builder.ToTable("ManufacturerTemplate");
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Name).IsRequired().HasMaxLength(400);
            builder.Property(p => p.ViewPath).IsRequired().HasMaxLength(400);
        }
    }
}