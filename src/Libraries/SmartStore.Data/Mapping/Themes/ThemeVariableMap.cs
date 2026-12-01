
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Themes;

namespace SmartStore.Data.Mapping.Themes
{

    public class ThemeVariableMap : IEntityTypeConfiguration<ThemeVariable>
    {
        public void Configure(EntityTypeBuilder<ThemeVariable> builder)
        {
            builder.ToTable("ThemeVariable");
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Theme).HasMaxLength(400);
            builder.Property(t => t.Name).HasMaxLength(400);
            builder.Property(t => t.Value).HasMaxLength(2000).IsRequired(false);
        }
    }

}
