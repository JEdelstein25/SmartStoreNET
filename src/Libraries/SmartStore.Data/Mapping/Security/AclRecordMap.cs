using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Security;

namespace SmartStore.Data.Mapping.Seo
{
    public partial class AclRecordMap : IEntityTypeConfiguration<AclRecord>
    {
        public void Configure(EntityTypeBuilder<AclRecord> builder)
        {
            builder.ToTable("AclRecord");
            builder.HasKey(lp => lp.Id);

            builder.Property(lp => lp.EntityName).IsRequired().HasMaxLength(400);
            builder.Property(x => x.IsIdle).IsRequired();

            builder.HasOne(tp => tp.CustomerRole)
                .WithMany()
                .HasForeignKey(tp => tp.CustomerRoleId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => new { x.EntityId, x.EntityName }, "IX_AclRecord_EntityId_EntityName");
        }
    }
}