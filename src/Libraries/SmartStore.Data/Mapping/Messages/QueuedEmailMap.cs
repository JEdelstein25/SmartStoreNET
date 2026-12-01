using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Messages;

namespace SmartStore.Data.Mapping.Messages
{
    public partial class QueuedEmailMap : IEntityTypeConfiguration<QueuedEmail>
    {
        public void Configure(EntityTypeBuilder<QueuedEmail> builder)
        {
            builder.ToTable("QueuedEmail");
            builder.HasKey(qe => qe.Id);

            builder.Property(qe => qe.From).IsRequired().HasMaxLength(500);
            builder.Property(qe => qe.To).IsRequired().HasMaxLength(500);
            builder.Property(qe => qe.ReplyTo).HasMaxLength(500);
            builder.Property(qe => qe.CC).HasMaxLength(500);
            builder.Property(qe => qe.Bcc).HasMaxLength(500);
            builder.Property(qe => qe.Subject).HasMaxLength(1000);
            builder.Property(qe => qe.Body).IsMaxLength();

            builder.HasOne(qe => qe.EmailAccount)
                .WithMany()
                .HasForeignKey(qe => qe.EmailAccountId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.CreatedOnUtc, "IX_QueuedEmail_CreatedOnUtc");
        }
    }
}