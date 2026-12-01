using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Localization;

namespace SmartStore.Data.Mapping.Localization
{
    public partial class LanguageMap : IEntityTypeConfiguration<Language>
    {
        public void Configure(EntityTypeBuilder<Language> builder)
        {
            builder.ToTable("Language");
            builder.HasKey(l => l.Id);
            builder.Property(l => l.Name).IsRequired().HasMaxLength(100);
            builder.Property(l => l.LanguageCulture).IsRequired().HasMaxLength(20);
            builder.Property(l => l.UniqueSeoCode).HasMaxLength(2);
            builder.Property(l => l.FlagImageFileName).HasMaxLength(50);


            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.DisplayOrder, "IX_Language_DisplayOrder");
        }
    }
}