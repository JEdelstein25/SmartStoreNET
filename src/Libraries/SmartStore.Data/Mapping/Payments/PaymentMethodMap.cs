using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Payments;

namespace SmartStore.Data.Mapping.Payments
{
    public partial class PaymentMethodMap : IEntityTypeConfiguration<PaymentMethod>
    {
        public void Configure(EntityTypeBuilder<PaymentMethod> builder)
        {
            builder.ToTable("PaymentMethod");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.PaymentMethodSystemName).IsRequired().HasMaxLength(4000);

            builder.Property(x => x.FullDescription).HasMaxLength(4000);

            builder.HasMany(pm => pm.RuleSets)
                .WithMany(rs => rs.PaymentMethods)
                .UsingJoinTable("RuleSet_PaymentMethod_Mapping", "PaymentMethod_Id", "RuleSetEntity_Id");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.RoundOrderTotalEnabled).HasLegacyDefaultValue(false);
            builder.Property(x => x.LimitedToStores).HasLegacyDefaultValue(false);
        }
    }
}
