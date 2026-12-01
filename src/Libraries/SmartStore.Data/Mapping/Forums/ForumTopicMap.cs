using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Forums;

namespace SmartStore.Data.Mapping.Forums
{
    public partial class ForumTopicMap : IEntityTypeConfiguration<ForumTopic>
    {
        public void Configure(EntityTypeBuilder<ForumTopic> builder)
        {
            builder.ToTable("Forums_Topic");
            builder.HasKey(ft => ft.Id);
            builder.Property(ft => ft.Subject).IsRequired().HasMaxLength(450);

            builder.Ignore(ft => ft.ForumTopicType);
            builder.Ignore(ft => ft.FirstPostId);

            builder.HasOne(ft => ft.Forum)
                .WithMany()
                .HasForeignKey(ft => ft.ForumId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade)
                .WithoutLegacyIndex();

            builder.HasOne(ft => ft.Customer)
               .WithMany(c => c.ForumTopics)
               .HasForeignKey(ft => ft.CustomerId)
               .IsRequired()
               .OnDelete(DeleteBehavior.NoAction);

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.ForumId, "IX_Forums_Topic_ForumId");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.Published).HasLegacyDefaultValue(true);
        }
    }
}
