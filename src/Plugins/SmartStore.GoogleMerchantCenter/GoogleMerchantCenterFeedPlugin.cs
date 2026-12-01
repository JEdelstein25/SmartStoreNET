using Microsoft.AspNetCore.Routing;
using SmartStore.Core.Plugins;
using SmartStore.Data.Setup.Plugins;
using SmartStore.GoogleMerchantCenter.Data;
using SmartStore.GoogleMerchantCenter.Providers;
using SmartStore.Services;
using SmartStore.Services.DataExchange.Export;

namespace SmartStore.GoogleMerchantCenter
{
    public class GoogleMerchantCenterFeedPlugin : BasePlugin, IConfigurable
    {
        private readonly ICommonServices _services;
        private readonly IExportProfileService _exportProfileService;
        private readonly GoogleProductObjectContext _context;

        public GoogleMerchantCenterFeedPlugin(ICommonServices services, IExportProfileService exportProfileService, GoogleProductObjectContext context)
        {
            _services = services;
            _exportProfileService = exportProfileService;
            _context = context;
        }

        public static string SystemName => "SmartStore.GoogleMerchantCenter";

        /// <summary>
        /// Gets a route for provider configuration
        /// </summary>
        /// <param name="actionName">Action name</param>
        /// <param name="controllerName">Controller name</param>
        /// <param name="routeValues">Route values</param>
        public void GetConfigurationRoute(out string actionName, out string controllerName, out RouteValueDictionary routeValues)
        {
            actionName = "Configure";
            controllerName = "FeedGoogleMerchantCenter";
            routeValues = new RouteValueDictionary { { "Namespaces", "SmartStore.GoogleMerchantCenter.Controllers" }, { "area", SystemName } };
        }

        /// <summary>
        /// Install plugin
        /// </summary>
        public override void Install()
        {
            // Creates the GoogleProduct table on a new database; a table 4.2 created stays as it is.
            PluginDatabase.Install(_context);

            _services.Localization.ImportPluginResourcesFromXml(this.PluginDescriptor);

            base.Install();
        }

        /// <summary>
        /// Uninstall plugin
        /// </summary>
        public override void Uninstall()
        {
            _services.Localization.DeleteLocaleStringResources(PluginDescriptor.ResourceRootKey);

            // Delete existing export profiles.
            var profiles = _exportProfileService.GetExportProfilesBySystemName(GmcXmlExportProvider.SystemName);
            profiles.Each(x => _exportProfileService.DeleteExportProfile(x, true));

            // Keep Google product table, as 4.2 did (PluginDatabase.Uninstall would drop it).

            base.Uninstall();
        }
    }
}
