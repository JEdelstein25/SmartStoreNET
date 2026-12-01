using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Customers;

namespace SmartStore.Data.Mapping.Customers
{
    public partial class WalletHistoryMap : IEntityTypeConfiguration<WalletHistory>
    {
        public void Configure(EntityTypeBuilder<WalletHistory> builder)
        {
            builder.ToTable("WalletHistory");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Amount).HasPrecision(18, 4);
            builder.Property(x => x.AmountBalance).HasPrecision(18, 4);
            builder.Property(x => x.AmountBalancePerStore).HasPrecision(18, 4);
            builder.Property(x => x.Message).HasMaxLength(1000);
            builder.Property(x => x.AdminComment).HasMaxLength(4000);

            builder.HasOne(x => x.Customer)
                .WithMany(x => x.WalletHistory)
                .HasForeignKey(x => x.CustomerId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.Order)
                .WithMany(x => x.WalletHistory)
                .HasForeignKey(x => x.OrderId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
