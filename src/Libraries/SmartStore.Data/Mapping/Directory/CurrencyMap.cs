using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Directory;

namespace SmartStore.Data.Mapping.Directory
{
    public partial class CurrencyMap : IEntityTypeConfiguration<Currency>
    {
        public void Configure(EntityTypeBuilder<Currency> builder)
        {
            builder.ToTable("Currency");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired().HasMaxLength(50);
            builder.Property(c => c.CurrencyCode).IsRequired().HasMaxLength(5);
            builder.Property(c => c.DisplayLocale).HasMaxLength(50);
            builder.Property(c => c.CustomFormatting).HasMaxLength(50);
            builder.Property(c => c.Rate).HasPrecision(18, 8); // // With virtual currencies (e.g. BitCoin) being so precise, we need to store rates up to 8 decimal places
            builder.Property(c => c.DomainEndings).HasMaxLength(1000);
            builder.Property(o => o.RoundOrderTotalDenominator).HasPrecision(18, 4);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.DisplayOrder, "IX_Currency_DisplayOrder");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.RoundOrderItemsEnabled).HasLegacyDefaultValue(false);
            builder.Property(x => x.RoundNumDecimals).HasLegacyDefaultValue(2);
            builder.Property(x => x.RoundOrderTotalEnabled).HasLegacyDefaultValue(false);
            builder.Property(x => x.RoundOrderTotalDenominator).HasLegacyDefaultValue(0m);
            builder.Property(x => x.RoundOrderTotalRule).HasLegacyDefaultValue(0);
        }
    }
}