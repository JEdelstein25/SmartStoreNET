using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Configuration;

namespace SmartStore.Data.Mapping.Configuration
{
    public partial class SettingMap : IEntityTypeConfiguration<Setting>
    {
        public void Configure(EntityTypeBuilder<Setting> builder)
        {
            builder.ToTable("Setting");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Name).IsRequired().HasMaxLength(400);
            builder.Property(x => x.Value).IsRequired().IsMaxLength(); //.HasMaxLength(2000);

            builder.HasIndex(x => x.Name).HasDatabaseName("IX_Setting_Name");
            builder.HasIndex(x => x.StoreId).HasDatabaseName("IX_Setting_StoreId");
        }
    }
}