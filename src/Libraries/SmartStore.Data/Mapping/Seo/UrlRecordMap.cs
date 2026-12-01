using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Seo;

namespace SmartStore.Data.Mapping.Seo
{
    public partial class UrlRecordMap : IEntityTypeConfiguration<UrlRecord>
    {
        public void Configure(EntityTypeBuilder<UrlRecord> builder)
        {
            builder.ToTable("UrlRecord");
            builder.HasKey(lp => lp.Id);

            builder.Property(lp => lp.EntityName).IsRequired().HasMaxLength(400);
            builder.Property(lp => lp.Slug).IsRequired().HasMaxLength(400);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.Slug, "IX_UrlRecord_Slug").IsUnique();
        }
    }
}