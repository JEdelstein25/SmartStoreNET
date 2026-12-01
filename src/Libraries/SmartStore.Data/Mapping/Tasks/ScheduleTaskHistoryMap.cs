using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Tasks;

namespace SmartStore.Data.Mapping.Tasks
{
    public partial class ScheduleTaskHistoryMap : IEntityTypeConfiguration<ScheduleTaskHistory>
    {
        public void Configure(EntityTypeBuilder<ScheduleTaskHistory> builder)
        {
            builder.ToTable("ScheduleTaskHistory");
            builder.Property(x => x.Error).IsMaxLength();
            builder.HasKey(x => x.Id);
            builder.Property(x => x.MachineName).IsRequired().HasMaxLength(400);
            builder.Property(x => x.Error);
            builder.Property(x => x.ProgressMessage).HasMaxLength(1000);

            builder.HasOne(x => x.ScheduleTask)
                .WithMany(x => x.ScheduleTaskHistory)
                .HasForeignKey(x => x.ScheduleTaskId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}