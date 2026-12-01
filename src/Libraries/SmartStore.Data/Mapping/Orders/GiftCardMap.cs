using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Data.Mapping.Orders
{
    public partial class GiftCardMap : IEntityTypeConfiguration<GiftCard>
    {
        public void Configure(EntityTypeBuilder<GiftCard> builder)
        {
            builder.ToTable("GiftCard");
            builder.HasKey(gc => gc.Id);

            builder.Property(gc => gc.Amount).HasPrecision(18, 4);

            builder.Ignore(gc => gc.GiftCardType);

            builder.HasOne(gc => gc.PurchasedWithOrderItem)
                .WithMany(orderItem => orderItem.AssociatedGiftCards)
                .HasForeignKey(gc => gc.PurchasedWithOrderItemId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}