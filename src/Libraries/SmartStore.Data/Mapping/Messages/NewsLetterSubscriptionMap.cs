using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Messages;

namespace SmartStore.Data.Mapping.Messages
{
    public partial class NewsLetterSubscriptionMap : IEntityTypeConfiguration<NewsLetterSubscription>
    {
        public void Configure(EntityTypeBuilder<NewsLetterSubscription> builder)
        {
            builder.ToTable("NewsLetterSubscription");
            builder.HasKey(nls => nls.Id);

            builder.Property(nls => nls.Email).IsRequired().HasMaxLength(255);

            // Defaults of the 4.2 schema.
            builder.Property(x => x.WorkingLanguageId).HasLegacyDefaultValue(0);
        }
    }
}