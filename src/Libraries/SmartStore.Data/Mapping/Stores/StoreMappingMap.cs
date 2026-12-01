using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Stores;

namespace SmartStore.Data.Mapping.Stores
{
    public partial class StoreMappingMap : IEntityTypeConfiguration<StoreMapping>
    {
        public void Configure(EntityTypeBuilder<StoreMapping> builder)
        {
            builder.ToTable("StoreMapping");
            builder.HasKey(sm => sm.Id);

            builder.Property(sm => sm.EntityName).IsRequired().HasMaxLength(400);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => new { x.EntityId, x.EntityName }, "IX_StoreMapping_EntityId_EntityName");
        }
    }
}