using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Tasks;

namespace SmartStore.Data.Mapping.Tasks
{
    public partial class ScheduleTaskMap : IEntityTypeConfiguration<ScheduleTask>
    {
        public void Configure(EntityTypeBuilder<ScheduleTask> builder)
        {
            builder.ToTable("ScheduleTask");
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Name).HasMaxLength(500).IsRequired();
            builder.Property(t => t.Type).HasMaxLength(800).IsRequired();
            builder.Property(t => t.Alias).HasMaxLength(500);
            builder.Property(t => t.CronExpression).HasMaxLength(1000);

            builder.Ignore(t => t.IsPending);
            builder.Ignore(t => t.LastHistoryEntry);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.RunPerMachine).HasLegacyDefaultValue(false);
            builder.Property(x => x.Priority).HasLegacyDefaultValue(0);
        }
    }
}