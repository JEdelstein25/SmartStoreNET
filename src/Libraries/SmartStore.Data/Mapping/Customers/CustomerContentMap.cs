using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Customers;

namespace SmartStore.Data.Mapping.Customers
{
    public partial class CustomerContentMap : IEntityTypeConfiguration<CustomerContent>
    {
        public void Configure(EntityTypeBuilder<CustomerContent> builder)
        {
            builder.ToTable("CustomerContent");

            builder.HasKey(cc => cc.Id);
            builder.Property(cc => cc.IpAddress).HasMaxLength(200);

            builder.HasOne(cc => cc.Customer)
                .WithMany(c => c.CustomerContent)
                .HasForeignKey(cc => cc.CustomerId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

        }
    }
}