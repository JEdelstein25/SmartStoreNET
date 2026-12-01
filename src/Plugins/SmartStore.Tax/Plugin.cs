using System;
using SmartStore.Core.Plugins;
using SmartStore.Data.Setup.Plugins;
using SmartStore.Services;
using SmartStore.Tax.Data;

namespace SmartStore.Tax
{

    public partial class Plugin : BasePlugin
    {
        private readonly ICommonServices _services;
        private readonly Lazy<TaxRateObjectContext> _dbContext;

        public Plugin(ICommonServices services, Lazy<TaxRateObjectContext> dbContext)
        {
            this._services = services;
            this._dbContext = dbContext;
        }

        public override void Install()
        {
            var settings = _services.Settings;
            var loc = _services.Localization;

            // Creates the TaxRate table unless an older version left it.
            PluginDatabase.Install(_dbContext.Value);

            // add resources
            loc.ImportPluginResourcesFromXml(this.PluginDescriptor);

            base.Install();
        }

        public override void Uninstall()
        {
            var settings = _services.Settings;
            var loc = _services.Localization;

            // delete resources
            loc.DeleteLocaleStringResources(this.PluginDescriptor.ResourceRootKey);
            loc.DeleteLocaleStringResources("Plugins.Tax.CountryStateZip");
            loc.DeleteLocaleStringResources("Plugins.Tax.FixedRate");

            // Drops the TaxRate table and its __MigrationHistory rows.
            PluginDatabase.Uninstall(_dbContext.Value);

            base.Uninstall();
        }
    }
}
