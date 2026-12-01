using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Discounts;

namespace SmartStore.Data.Mapping.Discounts
{
    public partial class DiscountUsageHistoryMap : IEntityTypeConfiguration<DiscountUsageHistory>
    {
        public void Configure(EntityTypeBuilder<DiscountUsageHistory> builder)
        {
            builder.ToTable("DiscountUsageHistory");
            builder.HasKey(duh => duh.Id);

            builder.HasOne(duh => duh.Discount)
                .WithMany()
                .HasForeignKey(duh => duh.DiscountId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(duh => duh.Order)
                .WithMany(o => o.DiscountUsageHistory)
                .HasForeignKey(duh => duh.OrderId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}