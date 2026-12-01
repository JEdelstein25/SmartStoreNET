using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Data.Mapping.Orders
{
    public partial class OrderItemMap : IEntityTypeConfiguration<OrderItem>
    {
        public void Configure(EntityTypeBuilder<OrderItem> builder)
        {
            builder.ToTable("OrderItem");
            builder.Property(x => x.AttributeDescription).IsMaxLength();
            builder.HasKey(orderItem => orderItem.Id);
            builder.Property(orderItem => orderItem.AttributeDescription);
            builder.Property(orderItem => orderItem.AttributesXml).IsMaxLength();
            builder.Property(orderItem => orderItem.BundleData).IsMaxLength();

            builder.Property(orderItem => orderItem.UnitPriceInclTax).HasPrecision(18, 4);
            builder.Property(orderItem => orderItem.UnitPriceExclTax).HasPrecision(18, 4);
            builder.Property(orderItem => orderItem.PriceInclTax).HasPrecision(18, 4);
            builder.Property(orderItem => orderItem.PriceExclTax).HasPrecision(18, 4);
            builder.Property(orderItem => orderItem.TaxRate).HasPrecision(18, 4);
            builder.Property(orderItem => orderItem.DiscountAmountInclTax).HasPrecision(18, 4);
            builder.Property(orderItem => orderItem.DiscountAmountExclTax).HasPrecision(18, 4);
            builder.Property(orderItem => orderItem.ItemWeight).HasPrecision(18, 4);
            builder.Property(orderItem => orderItem.ProductCost).HasPrecision(18, 4);

            builder.HasOne(orderItem => orderItem.Order)
                .WithMany(o => o.OrderItems)
                .HasForeignKey(orderItem => orderItem.OrderId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(orderItem => orderItem.Product)
                .WithMany()
                .HasForeignKey(orderItem => orderItem.ProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.OrderId, "IX_OrderItem_OrderId");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.DisplayDeliveryTime).HasLegacyDefaultValue(false);
        }
    }
}