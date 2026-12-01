using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Data.Mapping.Orders
{
    public partial class OrderMap : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.ToTable("Order");
            builder.Property(x => x.CustomerOrderComment).IsMaxLength();
            builder.Property(x => x.CheckoutAttributesXml).IsMaxLength();
            builder.Property(x => x.CheckoutAttributeDescription).IsMaxLength();
            builder.HasKey(o => o.Id);
            builder.Property(o => o.CurrencyRate).HasPrecision(18, 8);
            builder.Property(o => o.OrderSubtotalInclTax).HasPrecision(18, 4);
            builder.Property(o => o.OrderSubtotalExclTax).HasPrecision(18, 4);
            builder.Property(o => o.OrderSubTotalDiscountInclTax).HasPrecision(18, 4);
            builder.Property(o => o.OrderSubTotalDiscountExclTax).HasPrecision(18, 4);
            builder.Property(o => o.OrderShippingInclTax).HasPrecision(18, 4);
            builder.Property(o => o.OrderShippingExclTax).HasPrecision(18, 4);
            builder.Property(o => o.OrderShippingTaxRate).HasPrecision(18, 4);
            builder.Property(o => o.PaymentMethodAdditionalFeeInclTax).HasPrecision(18, 4);
            builder.Property(o => o.PaymentMethodAdditionalFeeExclTax).HasPrecision(18, 4);
            builder.Property(o => o.PaymentMethodAdditionalFeeTaxRate).HasPrecision(18, 4);
            builder.Property(o => o.OrderTax).HasPrecision(18, 4);
            builder.Property(o => o.OrderDiscount).HasPrecision(18, 4);
            builder.Property(o => o.CreditBalance).HasPrecision(18, 4);
            builder.Property(o => o.OrderTotalRounding).HasPrecision(18, 4);
            builder.Property(o => o.OrderTotal).HasPrecision(18, 4);
            builder.Property(o => o.RefundedAmount).HasPrecision(18, 4);
            builder.Property(o => o.OrderNumber).IsRequired(false);

            builder.Ignore(o => o.OrderStatus);
            builder.Ignore(o => o.PaymentStatus);
            builder.Ignore(o => o.ShippingStatus);
            builder.Ignore(o => o.CustomerTaxDisplayType);
            builder.Ignore(o => o.TaxRatesDictionary);

            builder.HasOne(o => o.Customer)
                .WithMany(c => c.Orders)
                .HasForeignKey(o => o.CustomerId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            //builder.HasRequired(o => o.BillingAddress).WithOptional().Map(x => x.MapKey("BillingAddressId")).WillCascadeOnDelete(false);
            //builder.HasOptional(o => o.ShippingAddress).WithOptionalDependent().Map(x => x.MapKey("ShippingAddressId")).WillCascadeOnDelete(false);
            builder.HasOne(o => o.BillingAddress)
                .WithMany()
                .HasForeignKey(o => o.BillingAddressId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(o => o.ShippingAddress)
                .WithMany()
                .HasForeignKey(o => o.ShippingAddressId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.CustomerId, "IX_Order_CustomerId");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.OrderTotalRounding).HasLegacyDefaultValue(0m);
            builder.Property(x => x.CreditBalance).HasLegacyDefaultValue(0m);
        }
    }
}