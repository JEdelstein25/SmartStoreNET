using Microsoft.EntityFrameworkCore;
using SmartStore.Data.Setup.Plugins;

namespace SmartStore.Tax.Data
{
    /// <summary>
    /// The context of the TaxRate table. <see cref="PluginDatabase"/> creates and drops the table on install and uninstall.
    /// </summary>
    public class TaxRateObjectContext : PluginObjectContext
    {
        public const string ALIASKEY = "sm_object_context_tax_country_state_zip";

        public TaxRateObjectContext(DbContextOptions<TaxRateObjectContext> options)
            : base(options)
        {
        }

        // The ContextKey of the EF6 migrations in 4.2. DO NOT CHANGE.
        public override string ContextKey => "SmartStore.TaxCountryStateZip";

        public override string HeadMigrationId => "201403112350417_Initial";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new TaxRateMap());

            base.OnModelCreating(modelBuilder);
        }
    }
}
