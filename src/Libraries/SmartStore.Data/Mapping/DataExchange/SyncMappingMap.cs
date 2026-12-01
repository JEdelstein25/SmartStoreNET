using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.DataExchange;

namespace SmartStore.Data.Mapping.DataExchange
{
    public partial class SyncMappingMap : IEntityTypeConfiguration<SyncMapping>
    {
        public void Configure(EntityTypeBuilder<SyncMapping> builder)
        {
            builder.ToTable("SyncMapping");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.EntityName).IsRequired().HasMaxLength(100);
            builder.Property(x => x.ContextName).IsRequired().HasMaxLength(100);
            builder.Property(x => x.SourceKey).IsRequired().HasMaxLength(150);
            builder.Property(x => x.SourceHash).HasMaxLength(40);
            builder.Property(x => x.CustomString).IsMaxLength();
        }
    }
}