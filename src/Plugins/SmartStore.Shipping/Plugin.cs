using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.Data.Setup.Plugins;
using SmartStore.Services.Configuration;
using SmartStore.Services.Localization;
using SmartStore.Shipping.Data;

namespace SmartStore.Shipping
{
    public class Plugin : BasePlugin
    {
        private readonly ILogger _logger;
        private readonly ISettingService _settingService;
        private readonly ILocalizationService _localizationService;
        private readonly ByTotalObjectContext _objectContext;

        /// <summary>
        /// Ctor
        /// </summary>
        /// <param name="logger">Logger</param>
        /// /// <param name="settingService">Settings service</param>
        /// /// <param name="settingService">Localization service</param>
        public Plugin(ILogger logger,
            ISettingService settingService,
            ILocalizationService localizationService,
            ByTotalObjectContext objectContext)
        {
            this._logger = logger;
            this._settingService = settingService;
            this._localizationService = localizationService;
            this._objectContext = objectContext;
        }

        /// <summary>
        /// Install the plugin
        /// </summary>
        public override void Install()
        {
            var shippingByTotalSettings = new ShippingByTotalSettings()
            {
                LimitMethodsToCreated = false,
                SmallQuantityThreshold = 0,
                SmallQuantitySurcharge = 0
            };
            _settingService.SaveSetting(shippingByTotalSettings);

            _localizationService.ImportPluginResourcesFromXml(this.PluginDescriptor);

            // Creates the ShippingByTotal table unless a 4.2 install left it, which keeps its rows and history.
            PluginDatabase.Install(_objectContext);

            base.Install();

            _logger.Info(string.Format("Plugin installed: SystemName: {0}, Version: {1}, Description: '{2}'", PluginDescriptor.SystemName, PluginDescriptor.Version, PluginDescriptor.FriendlyName));
        }

        /// <summary>
        /// Uninstall the plugin
        /// </summary>
        public override void Uninstall()
        {
            _settingService.DeleteSetting<ShippingByTotalSettings>();

            _localizationService.DeleteLocaleStringResources(PluginDescriptor.ResourceRootKey);

            // Drops the ShippingByTotal table and its __MigrationHistory rows.
            PluginDatabase.Uninstall(_objectContext);

            _localizationService.DeleteLocaleStringResources("Plugins.FriendlyName.Shipping.FixedRateShipping", false);

            base.Uninstall();
        }
    }
}
