using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Forums;

namespace SmartStore.Data.Mapping.Forums
{
    public partial class PrivateMessageMap : IEntityTypeConfiguration<PrivateMessage>
    {
        public void Configure(EntityTypeBuilder<PrivateMessage> builder)
        {
            builder.ToTable("Forums_PrivateMessage");
            builder.HasKey(pm => pm.Id);
            builder.Property(pm => pm.Subject).IsRequired().HasMaxLength(450);
            builder.Property(pm => pm.Text).IsRequired().IsMaxLength();

            builder.HasOne(pm => pm.FromCustomer)
               .WithMany()
               .HasForeignKey(pm => pm.FromCustomerId)
               .IsRequired()
               .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(pm => pm.ToCustomer)
               .WithMany()
               .HasForeignKey(pm => pm.ToCustomerId)
               .IsRequired()
               .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
