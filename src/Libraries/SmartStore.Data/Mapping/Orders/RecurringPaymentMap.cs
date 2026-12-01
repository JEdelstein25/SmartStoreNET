using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Data.Mapping.Orders
{
    public partial class RecurringPaymentMap : IEntityTypeConfiguration<RecurringPayment>
    {
        public void Configure(EntityTypeBuilder<RecurringPayment> builder)
        {
            builder.ToTable("RecurringPayment");
            builder.HasKey(rp => rp.Id);

            builder.Ignore(rp => rp.NextPaymentDate);
            builder.Ignore(rp => rp.CyclesRemaining);
            builder.Ignore(rp => rp.CyclePeriod);



            //builder.HasRequired(rp => rp.InitialOrder).WithOptional().Map(x => x.MapKey("InitialOrderId")).WillCascadeOnDelete(false);
            builder.HasOne(rp => rp.InitialOrder)
                .WithMany()
                .HasForeignKey(o => o.InitialOrderId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}