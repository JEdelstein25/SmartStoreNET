using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Forums;

namespace SmartStore.Data.Mapping.Forums
{
    public partial class ForumSubscriptionMap : IEntityTypeConfiguration<ForumSubscription>
    {
        public void Configure(EntityTypeBuilder<ForumSubscription> builder)
        {
            builder.ToTable("Forums_Subscription");
            builder.HasKey(fs => fs.Id);

            builder.HasOne(fs => fs.Customer)
                .WithMany()
                .HasForeignKey(fs => fs.CustomerId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.ForumId, "IX_Forums_Subscription_ForumId");
            builder.HasIndex(x => x.TopicId, "IX_Forums_Subscription_TopicId");
        }
    }
}
