using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Polls;

namespace SmartStore.Data.Mapping.Polls
{
    public partial class PollAnswerMap : IEntityTypeConfiguration<PollAnswer>
    {
        public void Configure(EntityTypeBuilder<PollAnswer> builder)
        {
            builder.ToTable("PollAnswer");
            builder.HasKey(pa => pa.Id);
            builder.Property(pa => pa.Name).IsRequired();

            builder.HasOne(pa => pa.Poll)
                .WithMany(p => p.PollAnswers)
                .HasForeignKey(pa => pa.PollId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.PollId, "IX_PollAnswer_PollId");
        }
    }
}