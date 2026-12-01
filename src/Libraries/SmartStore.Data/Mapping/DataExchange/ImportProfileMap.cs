using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain;

namespace SmartStore.Data.Mapping.DataExchange
{
    public partial class ImportProfileMap : IEntityTypeConfiguration<ImportProfile>
    {
        public void Configure(EntityTypeBuilder<ImportProfile> builder)
        {
            builder.ToTable("ImportProfile");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
            builder.Property(x => x.FolderName).IsRequired().HasMaxLength(100);
            builder.Property(x => x.KeyFieldNames).HasMaxLength(1000);
            builder.Property(x => x.FileTypeConfiguration).IsMaxLength();
            builder.Property(x => x.ExtraData).IsMaxLength();
            builder.Property(x => x.ColumnMapping).IsMaxLength();
            builder.Property(x => x.ResultInfo).IsMaxLength();

            builder.Ignore(x => x.FileType);
            builder.Ignore(x => x.EntityType);

            builder.HasOne(x => x.ScheduleTask)
                .WithMany()
                .HasForeignKey(x => x.SchedulingTaskId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.ImportRelatedData).HasLegacyDefaultValue(false);
        }
    }
}
