using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Mapping.Catalog
{
    public partial class CrossSellProductMap : IEntityTypeConfiguration<CrossSellProduct>
    {
        public void Configure(EntityTypeBuilder<CrossSellProduct> builder)
        {
            builder.ToTable("CrossSellProduct");
            builder.HasKey(c => c.Id);
        }
    }
}