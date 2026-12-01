using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Stores;

namespace SmartStore.Data.Mapping.Stores
{
    public partial class StoreMap : IEntityTypeConfiguration<Store>
    {
        public void Configure(EntityTypeBuilder<Store> builder)
        {
            builder.ToTable("Store");
            builder.Property(x => x.MsTileColor).IsMaxLength();
            builder.HasKey(s => s.Id);
            builder.Property(s => s.Name).IsRequired().HasMaxLength(400);
            builder.Property(s => s.Url).IsRequired().HasMaxLength(400);
            builder.Property(s => s.ContentDeliveryNetwork).HasMaxLength(400);
            builder.Property(s => s.SecureUrl).HasMaxLength(400);
            builder.Property(s => s.Hosts).HasMaxLength(1000);
            builder.Property(x => x.LogoMediaFileId).HasColumnName("LogoMediaFileId");

            builder.HasOne(s => s.PrimaryStoreCurrency)
                .WithMany()
                .HasForeignKey(s => s.PrimaryStoreCurrencyId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(s => s.PrimaryExchangeRateCurrency)
                .WithMany()
                .HasForeignKey(s => s.PrimaryExchangeRateCurrencyId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.PrimaryStoreCurrencyId).HasLegacyDefaultValue(1);
            builder.Property(x => x.PrimaryExchangeRateCurrencyId).HasLegacyDefaultValue(1);
            builder.Property(x => x.ForceSslForAllPages).HasLegacyDefaultValue(false);
        }
    }
}
