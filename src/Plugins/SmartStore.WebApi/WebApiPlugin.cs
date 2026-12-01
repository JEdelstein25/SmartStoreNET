using Microsoft.AspNetCore.Routing;
using SmartStore.Core.Plugins;
using SmartStore.Core.Security;
using SmartStore.Services.Configuration;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.WebApi;
using SmartStore.Web.Framework.WebApi.Caching;

namespace SmartStore.WebApi
{
    public class WebApiPlugin : BasePlugin, IConfigurable
    {
        private readonly IPermissionService _permissionService;
        private readonly ILocalizationService _localizationService;
        private readonly ISettingService _settingService;
        private readonly WebApiCachingControllingData _controllingData;
        private readonly WebApiCachingUserData _userData;

        public WebApiPlugin(
            IPermissionService permissionService,
            ILocalizationService localizationService,
            ISettingService settingService,
            WebApiCachingControllingData controllingData,
            WebApiCachingUserData userData)
        {
            _permissionService = permissionService;
            _localizationService = localizationService;
            _settingService = settingService;
            _controllingData = controllingData;
            _userData = userData;
        }

        public void GetConfigurationRoute(out string actionName, out string controllerName, out RouteValueDictionary routeValues)
        {
            actionName = "Configure";
            controllerName = "WebApi";
            routeValues = new RouteValueDictionary { { "area", WebApiGlobal.PluginSystemName } };
        }

        public override void Install()
        {
            _settingService.SaveSetting(new WebApiSettings());
            _localizationService.ImportPluginResourcesFromXml(PluginDescriptor);

            base.Install();

            _controllingData.Remove();
            _userData.Remove();
        }

        public override void Uninstall()
        {
            _controllingData.Remove();
            _userData.Remove();

            _settingService.DeleteSetting<WebApiSettings>();

            base.Uninstall();
        }
    }
}
