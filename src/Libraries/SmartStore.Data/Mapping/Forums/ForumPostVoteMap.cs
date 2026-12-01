using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Forums;

namespace SmartStore.Data.Mapping.Forums
{
    public partial class ForumPostVoteMap : IEntityTypeConfiguration<ForumPostVote>
    {
        public void Configure(EntityTypeBuilder<ForumPostVote> builder)
        {
            builder.ToTable("ForumPostVote");

            builder.HasOne(fpl => fpl.ForumPost)
                .WithMany(fp => fp.ForumPostVotes)
                .HasForeignKey(fpl => fpl.ForumPostId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
