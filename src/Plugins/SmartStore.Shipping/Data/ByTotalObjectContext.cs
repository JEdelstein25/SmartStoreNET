using Microsoft.EntityFrameworkCore;
using SmartStore.Data.Setup.Plugins;
using SmartStore.Shipping.Domain;

namespace SmartStore.Shipping.Data
{
    /// <summary>
    /// The plugin's own context: the ShippingByTotal table that SmartStoreNET 4.2 created with the EF6 migration 201403072202413_Initial.
    /// </summary>
    public class ByTotalObjectContext : PluginObjectContext
    {
        public const string ALIASKEY = "sm_object_context_shipping_by_total";

        public ByTotalObjectContext(DbContextOptions<ByTotalObjectContext> options)
            : base(options)
        {
        }

        // DO NOT CHANGE: the EF6 ContextKey and head migration in __MigrationHistory of shops that installed the plugin on 4.2.
        public override string ContextKey => "SmartStore.ShippingByTotal";

        public override string HeadMigrationId => "201403072202413_Initial";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Money columns are decimal(18,2), the EF6 default the 4.2 table was created with; the base conventions keep that shape.
            modelBuilder.Entity<ShippingByTotalRecord>(b =>
            {
                b.ToTable("ShippingByTotal");
                b.HasKey(x => x.Id);
                b.Property(x => x.Zip).HasMaxLength(400);
            });

            base.OnModelCreating(modelBuilder);
        }
    }
}
