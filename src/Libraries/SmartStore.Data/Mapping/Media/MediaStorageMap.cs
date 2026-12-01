using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Media;

namespace SmartStore.Data.Mapping.Media
{
    public partial class MediaStorageMap : IEntityTypeConfiguration<MediaStorage>
    {
        public void Configure(EntityTypeBuilder<MediaStorage> builder)
        {
            builder.ToTable("MediaStorage");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Data).IsRequired().IsMaxLength();
        }
    }
}
