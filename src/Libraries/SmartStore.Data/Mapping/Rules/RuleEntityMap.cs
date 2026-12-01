using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Rules.Domain;

namespace SmartStore.Data.Mapping.Rules
{
    public class RuleSetMap : IEntityTypeConfiguration<RuleSetEntity>
    {
        public void Configure(EntityTypeBuilder<RuleSetEntity> builder)
        {
            builder.ToTable("RuleSet");
        }
    }

    public class RuleMap : IEntityTypeConfiguration<RuleEntity>
    {
        public void Configure(EntityTypeBuilder<RuleEntity> builder)
        {
            builder.ToTable("Rule");
        }
    }
}