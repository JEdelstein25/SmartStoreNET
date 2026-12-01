using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Data.Mapping.Orders
{
    public partial class CheckoutAttributeValueMap : IEntityTypeConfiguration<CheckoutAttributeValue>
    {
        public void Configure(EntityTypeBuilder<CheckoutAttributeValue> builder)
        {
            builder.ToTable("CheckoutAttributeValue");
            builder.HasKey(cav => cav.Id);
            builder.Property(cav => cav.Name).IsRequired().HasMaxLength(400);
            builder.Property(cav => cav.PriceAdjustment).HasPrecision(18, 4);
            builder.Property(cav => cav.WeightAdjustment).HasPrecision(18, 4);

            builder.HasOne(x => x.MediaFile)
                .WithMany()
                .HasForeignKey(x => x.MediaFileId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(cav => cav.CheckoutAttribute)
                .WithMany(ca => ca.CheckoutAttributeValues)
                .HasForeignKey(cav => cav.CheckoutAttributeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}