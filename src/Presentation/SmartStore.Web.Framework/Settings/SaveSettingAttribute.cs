using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace SmartStore.Web.Framework.Settings
{
    /// <summary>
    /// Loads the action's <see cref="Core.Configuration.ISettings"/> parameters like <see cref="LoadSettingAttribute"/>,
    /// and saves them for the active store scope after the action ran, honoring the posted "override for store" checkboxes.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class SaveSettingAttribute : LoadSettingAttribute
    {
        private IFormCollection _form;
        private IDisposable _settingsWriteBatch;

        public SaveSettingAttribute()
            : base(true)
        {
        }

        public SaveSettingAttribute(bool updateParameterFromStore)
            : base(updateParameterFromStore)
        {
        }

        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            base.OnActionExecuting(filterContext);

            if (!filterContext.ModelState.IsValid)
            {
                return;
            }

            var request = filterContext.HttpContext.Request;
            _form = request.HasFormContentType ? request.Form : FormCollection.Empty;

            _settingsWriteBatch = Services.Settings.BeginScope();
        }

        public override void OnActionExecuted(ActionExecutedContext filterContext)
        {
            if (filterContext.ModelState.IsValid)
            {
                var (controllerName, areaName) = filterContext.Result switch
                {
                    RedirectToRouteResult x => (x.RouteValues?["controller"] as string, x.RouteValues?["area"] as string),
                    RedirectToActionResult x => (x.ControllerName, x.RouteValues?["area"] as string),
                    _ => (null, null)
                };

                // Insufficient permission. We must not save because the action did not run.
                var updateSettings = !(controllerName.IsCaseInsensitiveEqual("security") && areaName.IsCaseInsensitiveEqual("admin"));

                if (updateSettings)
                {
                    var settingHelper = new StoreDependingSettingHelper((filterContext.Controller as Controller)?.ViewData);

                    foreach (var param in _settingParams)
                    {
                        settingHelper.UpdateSettings(param.Instance, _form, _storeId, Services.Settings);
                    }
                }
            }

            if (_settingsWriteBatch != null)
            {
                _settingsWriteBatch.Dispose();
                _settingsWriteBatch = null;
            }

            base.OnActionExecuted(filterContext);
        }
    }
}
