using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Data.Mapping;
using SmartStore.ShippingByWeight.Domain;

namespace SmartStore.ShippingByWeight.Data
{
    public partial class ShippingByWeightRecordMap : IEntityTypeConfiguration<ShippingByWeightRecord>
    {
        public void Configure(EntityTypeBuilder<ShippingByWeightRecord> builder)
        {
            builder.ToTable("ShippingByWeight");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Zip).IsMaxLength();

            // The SmallQuantitySurcharge migration added both columns with a default of 0.
            builder.Property(x => x.SmallQuantitySurcharge).HasLegacyDefaultValue(0m);
            builder.Property(x => x.SmallQuantityThreshold).HasLegacyDefaultValue(0m);
        }
    }
}
