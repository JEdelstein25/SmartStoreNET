using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Topics;

namespace SmartStore.Data.Mapping.Topics
{
    public class TopicMap : IEntityTypeConfiguration<Topic>
    {
        public void Configure(EntityTypeBuilder<Topic> builder)
        {
            builder.ToTable("Topic");
            builder.Property(x => x.TitleTag).IsMaxLength();
            builder.HasKey(t => t.Id);
            builder.Property(t => t.ShortTitle).HasMaxLength(50);
            builder.Property(t => t.Intro).HasMaxLength(255);
            builder.Property(t => t.Body).IsMaxLength();
            builder.Property(t => t.HtmlId).HasMaxLength(128);
            builder.Property(t => t.BodyCssClass).HasMaxLength(512);
            //builder.Property(t => t.IsPublished).HasColumnAnnotation("defaultValue", true);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.IsSystemTopic).HasLegacyDefaultValue(false);
            builder.Property(x => x.SubjectToAcl).HasLegacyDefaultValue(false);
            builder.Property(x => x.IsPublished).HasLegacyDefaultValue(true);
        }
    }
}
