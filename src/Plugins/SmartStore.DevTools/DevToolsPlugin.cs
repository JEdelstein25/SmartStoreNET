using Microsoft.AspNetCore.Routing;
using SmartStore.Core.Caching;
using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.Services;

namespace SmartStore.DevTools
{
    [DisplayOrder(10)]
    [SystemName("Widgets.DevToolsDemo")]
    [FriendlyName("Dev-Tools Demo Widget")]
    public class DevToolsPlugin : BasePlugin, IConfigurable //, IWidget
    {
        private readonly ICommonServices _services;
        private readonly ICacheableRouteRegistrar _cacheableRouteRegistrar;

        public DevToolsPlugin(
            ICommonServices services,
            ICacheableRouteRegistrar cacheAbleRouteRegistrar)
        {
            _services = services;
            _cacheableRouteRegistrar = cacheAbleRouteRegistrar;

            Logger = NullLogger.Instance;
        }

        public ILogger Logger { get; set; }

        //public IList<string> GetWidgetZones() => new List<string> { "home_page_top" };

        //public void GetDisplayWidgetRoute(string widgetZone, object model, int storeId, out string actionName, out string controllerName, out RouteValueDictionary routeValues)
        //{
        //	actionName = "MyDemoWidget";
        //	controllerName = "DevTools";

        //	routeValues = new RouteValueDictionary
        //	{
        //		{ "Namespaces", "SmartStore.DevTools.Controllers" },
        //		{ "area", "SmartStore.DevTools" }
        //	};
        //}

        public void GetConfigurationRoute(out string actionName, out string controllerName, out RouteValueDictionary routeValues)
        {
            actionName = "Configure";
            controllerName = "DevTools";
            routeValues = new RouteValueDictionary() { { "area", "SmartStore.DevTools" } };
        }

        public override void Install()
        {
            // Example for how to add a route to the output cache
            //_cacheableRouteRegistrar.RegisterCacheableRoute("SmartStore.DevTools/DevTools/PublicInfo");

            _services.Settings.SaveSetting(new ProfilerSettings());

            base.Install();

            Logger.Info(string.Format("Plugin installed: SystemName: {0}, Version: {1}, Description: '{2}'", PluginDescriptor.SystemName, PluginDescriptor.Version, PluginDescriptor.FriendlyName));
        }

        public override void Uninstall()
        {
            // Example for how to remove a route from the output cache
            //_cacheableRouteRegistrar.RemoveCacheableRoute("SmartStore.DevTools/DevTools/PublicInfo");

            _services.Settings.DeleteSetting<ProfilerSettings>();

            base.Uninstall();
        }
    }
}
