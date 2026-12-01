using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Data.Mapping.Orders
{
    public partial class GiftCardUsageHistoryMap : IEntityTypeConfiguration<GiftCardUsageHistory>
    {
        public void Configure(EntityTypeBuilder<GiftCardUsageHistory> builder)
        {
            builder.ToTable("GiftCardUsageHistory");
            builder.HasKey(gcuh => gcuh.Id);
            builder.Property(gcuh => gcuh.UsedValue).HasPrecision(18, 4);
            //builder.Property(gcuh => gcuh.UsedValueInCustomerCurrency).HasPrecision(18, 4);

            builder.HasOne(gcuh => gcuh.GiftCard)
                .WithMany(gc => gc.GiftCardUsageHistory)
                .HasForeignKey(gcuh => gcuh.GiftCardId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(gcuh => gcuh.UsedWithOrder)
                .WithMany(o => o.GiftCardUsageHistory)
                .HasForeignKey(gcuh => gcuh.UsedWithOrderId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}