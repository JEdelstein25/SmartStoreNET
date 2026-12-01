using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain;

namespace SmartStore.Data.Mapping.DataExchange
{
    public partial class ExportProfileMap : IEntityTypeConfiguration<ExportProfile>
    {
        public void Configure(EntityTypeBuilder<ExportProfile> builder)
        {
            builder.ToTable("ExportProfile");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
            builder.Property(x => x.FolderName).IsRequired().HasMaxLength(400);
            builder.Property(x => x.SystemName).HasMaxLength(400);
            builder.Property(x => x.ProviderSystemName).IsRequired().HasMaxLength(4000);
            builder.Property(x => x.Filtering).IsMaxLength();
            builder.Property(x => x.Projection).IsMaxLength();
            builder.Property(x => x.ProviderConfigData).IsMaxLength();
            builder.Property(x => x.ResultInfo).IsMaxLength();
            builder.Property(x => x.CompletedEmailAddresses).HasMaxLength(400);
            builder.Property(x => x.FileNamePattern).HasMaxLength(400);

            builder.HasOne(x => x.ScheduleTask)
                .WithMany()
                .HasForeignKey(x => x.SchedulingTaskId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.ExportRelatedData).HasLegacyDefaultValue(false);
        }
    }
}
