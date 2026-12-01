using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Tax.Domain;

namespace SmartStore.Tax.Data
{
    public partial class TaxRateMap : IEntityTypeConfiguration<TaxRate>
    {
        public void Configure(EntityTypeBuilder<TaxRate> builder)
        {
            builder.ToTable("TaxRate");
            builder.HasKey(tr => tr.Id);
            // nvarchar(4000), as the 4.2 migration created it (201403112350417_Initial).
            builder.Property(tr => tr.Zip).HasMaxLength(4000);
            builder.Property(tr => tr.Percentage).HasPrecision(18, 4);
        }
    }
}
