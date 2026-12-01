using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Logging;

namespace SmartStore.Data.Mapping.Logging
{
    public partial class ActivityLogMap : IEntityTypeConfiguration<ActivityLog>
    {
        public void Configure(EntityTypeBuilder<ActivityLog> builder)
        {
            builder.ToTable("ActivityLog");
            builder.HasKey(al => al.Id);
            builder.Property(al => al.Comment).IsRequired().IsMaxLength();

            builder.HasOne(al => al.ActivityLogType)
                .WithMany()
                .HasForeignKey(al => al.ActivityLogTypeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(al => al.Customer)
                .WithMany()
                .HasForeignKey(al => al.CustomerId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.CreatedOnUtc, "IX_ActivityLog_CreatedOnUtc");
        }
    }
}
