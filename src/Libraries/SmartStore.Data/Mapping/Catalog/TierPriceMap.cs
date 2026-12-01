using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class TierPriceMap : IEntityTypeConfiguration<TierPrice>
    {
        public void Configure(EntityTypeBuilder<TierPrice> builder)
        {
            builder.ToTable("TierPrice");
            builder.HasKey(tp => tp.Id);
            builder.Property(tp => tp.Price).HasPrecision(18, 4);

            builder.HasOne(tp => tp.Product)
                .WithMany(p => p.TierPrices)
                .HasForeignKey(tp => tp.ProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(tp => tp.CustomerRole)
                .WithMany()
                .HasForeignKey(tp => tp.CustomerRoleId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.ProductId, "IX_TierPrice_ProductId");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.CalculationMethod).HasLegacyDefaultValue(0);
        }
    }
}