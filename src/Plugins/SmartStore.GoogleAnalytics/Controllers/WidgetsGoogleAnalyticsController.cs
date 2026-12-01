using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SmartStore.ComponentModel;
using SmartStore.GoogleAnalytics.Components;
using SmartStore.GoogleAnalytics.Models;
using SmartStore.GoogleAnalytics.Services;
using SmartStore.Services.Configuration;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Filters;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Framework.Settings;

namespace SmartStore.GoogleAnalytics.Controllers
{
    [Area("SmartStore.GoogleAnalytics")]
    public class WidgetsGoogleAnalyticsController : SmartController
    {
        private readonly ISettingService _settingService;

        public WidgetsGoogleAnalyticsController(ISettingService settingService)
        {
            _settingService = settingService;
        }

        [AdminAuthorize, LoadSetting]
        public IActionResult Configure(GoogleAnalyticsSettings settings)
        {
            var model = new ConfigurationModel();
            MiniMapper.Map(settings, model);

            model.ZoneId = settings.WidgetZone;
            model.AvailableZones.Add(new SelectListItem { Text = "<head> HTML tag", Value = "head_html_tag" });
            model.AvailableZones.Add(new SelectListItem { Text = "Before <body> end HTML tag", Value = "body_end_html_tag_before" });

            return View(model);
        }

        [HttpPost, AdminAuthorize, FormValueRequired("save")]
        [ValidateAntiForgeryToken]
        public IActionResult Configure(ConfigurationModel model, IFormCollection form)
        {
            var storeDependingSettingHelper = new StoreDependingSettingHelper(ViewData);
            var storeScope = this.GetActiveStoreScopeConfiguration(Services.StoreService, Services.WorkContext);
            var settings = Services.Settings.LoadSetting<GoogleAnalyticsSettings>(storeScope);

            ModelState.Clear();

            MiniMapper.Map(model, settings);
            settings.WidgetZone = model.ZoneId;

            using (Services.Settings.BeginScope())
            {
                storeDependingSettingHelper.UpdateSettings(settings, form, storeScope, Services.Settings);
            }

            using (Services.Settings.BeginScope())
            {
                _settingService.SaveSetting(settings, x => x.WidgetZone, 0, false);
            }

            return RedirectToConfiguration("SmartStore.GoogleAnalytics", true);
        }

        [AdminAuthorize, HttpPost]
        [ActionName("Configure"), FormValueRequired("restore-scripts")]
        [ValidateAntiForgeryToken]
        public IActionResult RestoreScripts()
        {
            var storeDependingSettingHelper = new StoreDependingSettingHelper(ViewData);
            var storeScope = this.GetActiveStoreScopeConfiguration(Services.StoreService, Services.WorkContext);
            var settings = Services.Settings.LoadSetting<GoogleAnalyticsSettings>(storeScope);

            settings.TrackingScript = GoogleAnalyticsScriptHelper.GetTrackingScript();
            settings.EcommerceScript = GoogleAnalyticsScriptHelper.GetEcommerceScript();
            settings.EcommerceDetailScript = GoogleAnalyticsScriptHelper.GetEcommerceDetailScript();

            _settingService.SaveSetting(settings, storeScope);

            return RedirectToConfiguration("SmartStore.GoogleAnalytics", true);
        }

        public IActionResult PublicInfo(string widgetZone)
        {
            return ViewComponent(typeof(GoogleAnalyticsViewComponent), new { widgetZone });
        }
    }
}