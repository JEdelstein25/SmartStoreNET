using Microsoft.EntityFrameworkCore;
using SmartStore.Data.Setup.Plugins;
using SmartStore.ShippingByWeight.Domain;

namespace SmartStore.ShippingByWeight.Data
{
    /// <summary>
    /// The plugin's context: the ShippingByWeight table as SmartStoreNET 4.2's three EF6 migrations left it.
    /// </summary>
    public class ShippingByWeightObjectContext : PluginObjectContext
    {
        public const string ALIASKEY = "sm_object_context_shipping_weight_zip";

        public ShippingByWeightObjectContext(DbContextOptions<ShippingByWeightObjectContext> options)
            : base(options)
        {
        }

        public override string ContextKey => "SmartStore.ShippingByWeight";

        public override string HeadMigrationId => "201506290747117_ZipCode";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new ShippingByWeightRecordMap());

            base.OnModelCreating(modelBuilder);
        }
    }
}
