using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Directory;

namespace SmartStore.Data.Mapping.Directory
{
    public partial class DeliveryTimeMap : IEntityTypeConfiguration<DeliveryTime>
    {
        public void Configure(EntityTypeBuilder<DeliveryTime> builder)
        {
            builder.ToTable("DeliveryTime");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired().HasMaxLength(50);
            builder.Property(c => c.ColorHexValue).IsRequired().HasMaxLength(50);
            builder.Property(c => c.DisplayLocale).HasMaxLength(50);
            builder.Property(c => c.DisplayOrder);
        }
    }
}