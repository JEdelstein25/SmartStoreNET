using System;
using Microsoft.EntityFrameworkCore;
using SmartStore.Data.Mapping;
using SmartStore.Data.Setup.Plugins;
using SmartStore.GoogleMerchantCenter.Domain;

namespace SmartStore.GoogleMerchantCenter.Data
{
    public class GoogleProductObjectContext : PluginObjectContext
    {
        public const string ALIASKEY = "sm_object_context_google_product";

        public GoogleProductObjectContext(DbContextOptions<GoogleProductObjectContext> options)
            : base(options)
        {
        }

        public override string ContextKey => "SmartStore.FeedGoogle"; // DO NOT CHANGE!

        public override string HeadMigrationId => "201705250945238_Indexes";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // The GoogleProduct table as the five EF6 migrations of 4.2 left it (Initial, IsTouched, IsActive, IsBundle, Indexes).
            modelBuilder.Entity<GoogleProductRecord>(b =>
            {
                b.ToTable("GoogleProduct");
                b.HasIndex(x => x.ProductId, "IX_ProductId");
                b.HasIndex(x => x.IsTouched, "IX_IsTouched");
                b.HasIndex(x => x.Export, "IX_Export");
                b.Property(x => x.IsTouched).HasLegacyDefaultValue(false);
                b.Property(x => x.Export).HasLegacyDefaultValue(true);
                b.Property(x => x.Multipack).HasLegacyDefaultValue(0);
                // 4.2 has the time its migration ran as the default; any date stands for it.
                b.Property(x => x.CreatedOnUtc).HasLegacyDefaultValue(new DateTime(1900, 1, 1));
                b.Property(x => x.UpdatedOnUtc).HasLegacyDefaultValue(new DateTime(1900, 1, 1));
                b.Property(x => x.EnergyEfficiencyClass).HasMaxLength(50);
                b.Property(x => x.CustomLabel0).HasMaxLength(100);
                b.Property(x => x.CustomLabel1).HasMaxLength(100);
                b.Property(x => x.CustomLabel2).HasMaxLength(100);
                b.Property(x => x.CustomLabel3).HasMaxLength(100);
                b.Property(x => x.CustomLabel4).HasMaxLength(100);
            });

            // The core Product table, read-only, so the admin grid can join it with GoogleProduct in one query.
            // Mapped as a view: it is not one of the model's tables, so PluginDatabase never creates or drops it.
            modelBuilder.Entity<GoogleProductGridProduct>(b =>
            {
                b.ToView("Product");
            });

            base.OnModelCreating(modelBuilder);
        }
    }
}
