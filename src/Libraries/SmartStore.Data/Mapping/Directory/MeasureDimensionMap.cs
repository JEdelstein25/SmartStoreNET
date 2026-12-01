using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Directory;

namespace SmartStore.Data.Mapping.Directory
{
    public partial class MeasureDimensionMap : IEntityTypeConfiguration<MeasureDimension>
    {
        public void Configure(EntityTypeBuilder<MeasureDimension> builder)
        {
            builder.ToTable("MeasureDimension");
            builder.HasKey(m => m.Id);
            builder.Property(m => m.Name).IsRequired().HasMaxLength(100);
            builder.Property(m => m.SystemKeyword).IsRequired().HasMaxLength(100);
            builder.Property(m => m.Ratio).HasPrecision(18, 8);
        }
    }
}