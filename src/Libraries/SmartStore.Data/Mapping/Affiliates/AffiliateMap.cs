using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Affiliates;

namespace SmartStore.Data.Mapping.Affiliates
{
    public partial class AffiliateMap : IEntityTypeConfiguration<Affiliate>
    {
        public void Configure(EntityTypeBuilder<Affiliate> builder)
        {
            builder.ToTable("Affiliate");
            builder.HasKey(a => a.Id);

            builder.HasOne(a => a.Address).WithMany().HasForeignKey(x => x.AddressId).IsRequired().OnDelete(DeleteBehavior.NoAction);

        }
    }
}