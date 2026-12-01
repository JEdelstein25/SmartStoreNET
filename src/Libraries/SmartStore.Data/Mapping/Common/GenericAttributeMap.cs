using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Common;

namespace SmartStore.Data.Mapping.Common
{
    public partial class GenericAttributeMap : IEntityTypeConfiguration<GenericAttribute>
    {
        public void Configure(EntityTypeBuilder<GenericAttribute> builder)
        {
            builder.ToTable("GenericAttribute");
            builder.HasKey(ga => ga.Id);

            builder.Property(ga => ga.KeyGroup).IsRequired().HasMaxLength(400);
            builder.Property(ga => ga.Key).IsRequired().HasMaxLength(400);
            builder.Property(ga => ga.Value).IsRequired().IsMaxLength();

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => new { x.EntityId, x.KeyGroup }, "IX_GenericAttribute_EntityId_and_KeyGroup");
        }
    }
}