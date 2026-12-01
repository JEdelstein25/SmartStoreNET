using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Data.Mapping.Orders
{
    public partial class ShoppingCartItemMap : IEntityTypeConfiguration<ShoppingCartItem>
    {
        public void Configure(EntityTypeBuilder<ShoppingCartItem> builder)
        {
            builder.ToTable("ShoppingCartItem");
            builder.HasKey(sci => sci.Id);

            builder.Property(sci => sci.CustomerEnteredPrice).HasPrecision(18, 4);
            builder.Property(sci => sci.AttributesXml).IsMaxLength();

            builder.Ignore(sci => sci.ShoppingCartType);
            builder.Ignore(sci => sci.IsFreeShipping);
            builder.Ignore(sci => sci.IsShipEnabled);
            builder.Ignore(sci => sci.IsTaxExempt);

            builder.HasOne(sci => sci.Customer)
                .WithMany(c => c.ShoppingCartItems)
                .HasForeignKey(sci => sci.CustomerId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(sci => sci.Product)
                .WithMany()
                .HasForeignKey(sci => sci.ProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(sci => sci.BundleItem)
                .WithMany()
                .HasForeignKey(sci => sci.BundleItemId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => new { x.ShoppingCartTypeId, x.CustomerId }, "IX_ShoppingCartItem_ShoppingCartTypeId_CustomerId");
        }
    }
}
