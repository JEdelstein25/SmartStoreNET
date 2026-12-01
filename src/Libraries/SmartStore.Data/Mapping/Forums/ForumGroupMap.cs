using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Forums;

namespace SmartStore.Data.Mapping.Forums
{
    public partial class ForumGroupMap : IEntityTypeConfiguration<ForumGroup>
    {
        public void Configure(EntityTypeBuilder<ForumGroup> builder)
        {
            builder.ToTable("Forums_Group");
            builder.HasKey(fg => fg.Id);
            builder.Property(fg => fg.Name).IsRequired().HasMaxLength(200);
            builder.Property(fg => fg.Description).IsMaxLength();

            // Created by SQL in the EF6 migrations (Sql/Indexes*.sql).
            builder.HasIndex(x => x.DisplayOrder, "IX_Forums_Group_DisplayOrder");

            // Defaults of the 4.2 schema.
            builder.Property(x => x.SubjectToAcl).HasLegacyDefaultValue(false);
        }
    }
}
