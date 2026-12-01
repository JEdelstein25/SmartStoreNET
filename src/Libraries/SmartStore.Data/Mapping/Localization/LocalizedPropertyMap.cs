using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Localization;

namespace SmartStore.Data.Mapping.Localization
{
    public partial class LocalizedPropertyMap : IEntityTypeConfiguration<LocalizedProperty>
    {
        public void Configure(EntityTypeBuilder<LocalizedProperty> builder)
        {
            builder.ToTable("LocalizedProperty");
            builder.HasKey(lp => lp.Id);

            builder.Property(lp => lp.LocaleKeyGroup).IsRequired().HasMaxLength(400);
            builder.Property(lp => lp.LocaleKey).IsRequired().HasMaxLength(400);
            builder.Property(lp => lp.LocaleValue).IsRequired().IsMaxLength();

            builder.HasOne(lp => lp.Language)
                .WithMany()
                .HasForeignKey(lp => lp.LanguageId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade)
                .WithoutLegacyIndex();

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.Id, "IX_LocalizedProperty_Key").IncludeColumns(x => new { x.EntityId, x.LocaleKey, x.LocaleKeyGroup });
        }
    }
}