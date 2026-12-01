using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Data.Mapping.Orders
{
    public partial class CheckoutAttributeMap : IEntityTypeConfiguration<CheckoutAttribute>
    {
        public void Configure(EntityTypeBuilder<CheckoutAttribute> builder)
        {
            builder.ToTable("CheckoutAttribute");
            builder.HasKey(ca => ca.Id);
            builder.Property(ca => ca.Name).IsRequired().HasMaxLength(400);

            builder.Ignore(pva => pva.AttributeControlType);
        }
    }
}