using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Customers;

namespace SmartStore.Data.Mapping.Customers
{
    public partial class RewardPointsHistoryMap : IEntityTypeConfiguration<RewardPointsHistory>
    {
        public void Configure(EntityTypeBuilder<RewardPointsHistory> builder)
        {
            builder.ToTable("RewardPointsHistory");
            builder.HasKey(rph => rph.Id);

            builder.Property(rph => rph.UsedAmount).HasPrecision(18, 4);
            //builder.Property(rph => rph.UsedAmountInCustomerCurrency).HasPrecision(18, 4);

            builder.HasOne(rph => rph.Customer)
                .WithMany(c => c.RewardPointsHistory)
                .HasForeignKey(rph => rph.CustomerId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(rph => rph.UsedWithOrder)
                .WithOne(o => o.RedeemedRewardPointsEntry)
                .HasForeignKey<RewardPointsHistory>("UsedWithOrder_Id")
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}