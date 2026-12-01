using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Directory;

namespace SmartStore.Data.Mapping.Directory
{
    public partial class CountryMap : IEntityTypeConfiguration<Country>
    {
        public void Configure(EntityTypeBuilder<Country> builder)
        {
            builder.ToTable("Country");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired().HasMaxLength(100);
            builder.Property(c => c.TwoLetterIsoCode).HasMaxLength(2);
            builder.Property(c => c.ThreeLetterIsoCode).HasMaxLength(3);

            builder.HasOne(x => x.DefaultCurrency)
                .WithMany()
                .HasForeignKey(x => x.DefaultCurrencyId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.DisplayOrder, "IX_Country_DisplayOrder");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.DisplayCookieManager).HasLegacyDefaultValue(true);
        }
    }
}