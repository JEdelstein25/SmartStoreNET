using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Shipping;

namespace SmartStore.Data.Mapping.Shipping
{
    public class ShippingMethodMap : IEntityTypeConfiguration<ShippingMethod>
    {
        public void Configure(EntityTypeBuilder<ShippingMethod> builder)
        {
            builder.ToTable("ShippingMethod");
            builder.HasKey(sm => sm.Id);

            builder.Property(sm => sm.Name).IsRequired().HasMaxLength(400);

            builder.HasMany(sm => sm.RuleSets)
                .WithMany(rs => rs.ShippingMethods)
                .UsingJoinTable("RuleSet_ShippingMethod_Mapping", "ShippingMethod_Id", "RuleSetEntity_Id");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.LimitedToStores).HasLegacyDefaultValue(false);
        }
    }
}
