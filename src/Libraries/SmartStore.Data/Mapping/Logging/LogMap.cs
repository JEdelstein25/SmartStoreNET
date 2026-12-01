using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Logging;

namespace SmartStore.Data.Mapping.Logging
{
    public partial class LogMap : IEntityTypeConfiguration<Log>
    {
        public void Configure(EntityTypeBuilder<Log> builder)
        {
            builder.ToTable("Log");
            builder.HasKey(l => l.Id);
            builder.Property(l => l.ShortMessage).IsRequired().HasMaxLength(4000);
            builder.Property(l => l.Logger).IsRequired().HasMaxLength(400);
            builder.Property(l => l.FullMessage).IsMaxLength();
            builder.Property(l => l.IpAddress).HasMaxLength(200);
            builder.Property(l => l.UserName).HasMaxLength(100);
            builder.Property(l => l.HttpMethod).HasMaxLength(10);
            builder.Property(l => l.PageUrl).HasMaxLength(1500);
            builder.Property(l => l.ReferrerUrl).HasMaxLength(1500);

            builder.Ignore(l => l.LogLevel);

            builder.HasOne(l => l.Customer)
                .WithMany()
                .HasForeignKey(l => l.CustomerId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);


            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.CreatedOnUtc, "IX_Log_CreatedOnUtc");
        }
    }
}