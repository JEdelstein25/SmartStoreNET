using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;

namespace SmartStore.Data.Mapping.Customers
{
    public partial class CustomerMap : IEntityTypeConfiguration<Customer>
    {
        public void Configure(EntityTypeBuilder<Customer> builder)
        {
            builder.ToTable("Customer");
            builder.Property(x => x.LastUserDeviceType).IsMaxLength();
            builder.Property(x => x.LastUserAgent).IsMaxLength();
            builder.Property(x => x.TimeZoneId).IsMaxLength();
            builder.Property(x => x.Gender).IsMaxLength();
            builder.HasKey(c => c.Id);
            builder.Property(u => u.Username).HasMaxLength(500);
            builder.Property(u => u.Email).HasMaxLength(500);
            builder.Property(u => u.SystemName).HasMaxLength(500);
            builder.Property(u => u.Password).HasMaxLength(500);
            builder.Property(u => u.PasswordSalt).HasMaxLength(500);
            builder.Property(u => u.LastIpAddress).HasMaxLength(100);

            builder.Property(u => u.Title).HasMaxLength(100);
            builder.Property(u => u.Salutation).HasMaxLength(50);
            builder.Property(u => u.FirstName).HasMaxLength(225);
            builder.Property(u => u.LastName).HasMaxLength(225);
            builder.Property(u => u.FullName).HasMaxLength(450);
            builder.Property(u => u.Company).HasMaxLength(255);
            builder.Property(u => u.CustomerNumber).HasMaxLength(100);

            builder.Ignore(u => u.PasswordFormat);

            builder.HasMany(c => c.Addresses)
                .WithMany()
                .UsingJoinTable("CustomerAddresses", "Customer_Id", "Address_Id");

            builder.HasOne(c => c.BillingAddress)
                .WithMany()
                .HasForeignKey("BillingAddress_Id")
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(c => c.ShippingAddress)
                .WithMany()
                .HasForeignKey("ShippingAddress_Id")
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            // Columns the 4.2 schema still has from earlier versions; nothing reads them.
            builder.Property<string>("ZipPostalCode").IsMaxLength();
            builder.Property<int>("CountryId").HasLegacyDefaultValue(0);
            builder.Property<int?>("CurrencyId");
            builder.Property<int>("LanguageId").HasLegacyDefaultValue(0);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.CustomerGuid, "IX_Customer_CustomerGuid");
            builder.HasIndex(x => x.Email, "IX_Customer_Email");
            builder.HasIndex(x => x.Username, "IX_Customer_Username");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.VatNumberStatusId).HasLegacyDefaultValue(0);
            builder.Property(x => x.TaxDisplayTypeId).HasLegacyDefaultValue(0);
        }
    }
}