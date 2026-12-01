using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain;

namespace SmartStore.Data.Mapping.DataExchange
{
    public class ExportDeploymentMap : IEntityTypeConfiguration<ExportDeployment>
    {
        public void Configure(EntityTypeBuilder<ExportDeployment> builder)
        {
            builder.ToTable("ExportDeployment");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
            builder.Property(x => x.ResultInfo).IsMaxLength();
            builder.Property(x => x.Username).HasMaxLength(400);
            builder.Property(x => x.Password).HasMaxLength(400);
            builder.Property(x => x.Url).HasMaxLength(4000);
            builder.Property(x => x.FileSystemPath).HasMaxLength(400);
            builder.Property(x => x.SubFolder).HasMaxLength(400);
            builder.Property(x => x.EmailAddresses).HasMaxLength(4000);
            builder.Property(x => x.EmailSubject).HasMaxLength(400);

            builder.Ignore(x => x.DeploymentType);

            builder.HasOne(x => x.Profile)
                .WithMany(x => x.Deployments)
                .HasForeignKey(x => x.ProfileId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
