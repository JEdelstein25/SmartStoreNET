using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Polls;

namespace SmartStore.Data.Mapping.Polls
{
    public partial class PollVotingRecordMap : IEntityTypeConfiguration<PollVotingRecord>
    {
        public void Configure(EntityTypeBuilder<PollVotingRecord> builder)
        {
            builder.ToTable("PollVotingRecord");
            //commented because it's already configured by CustomerContentMap class
            //builder.HasKey(pr => pr.Id);

            builder.HasOne(pvr => pvr.PollAnswer)
                .WithMany(pa => pa.PollVotingRecords)
                .HasForeignKey(pvr => pvr.PollAnswerId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}