using System;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartStore.Services;
using SmartStore.Services.Common;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.UI;

namespace SmartStore.DevTools.Filters
{
    public class ProfilerFilter : IActionFilter, IResultFilter
    {
        private readonly ICommonServices _services;
        private readonly Lazy<IWidgetProvider> _widgetProvider;
        private readonly Lazy<ProfilerSettings> _profilerSettings;
        private readonly Lazy<IMobileDeviceHelper> _mobileDeviceHelper;

        public ProfilerFilter(
            ICommonServices services,
            Lazy<IWidgetProvider> widgetProvider,
            Lazy<ProfilerSettings> profilerSettings,
            Lazy<IMobileDeviceHelper> mobileDeviceHelper)
        {
            _services = services;
            _widgetProvider = widgetProvider;
            _profilerSettings = profilerSettings;
            _mobileDeviceHelper = mobileDeviceHelper;
        }

        public void OnActionExecuting(ActionExecutingContext filterContext)
        {
            if (!_profilerSettings.Value.EnableMiniProfilerInPublicStore)
                return;

            var areaName = filterContext.RouteData.Values["area"] as string;
            var area = areaName.HasValue() ? areaName + "." : string.Empty;
            var controller = filterContext.Controller.GetType().Name + ".";
            var action = (filterContext.ActionDescriptor as ControllerActionDescriptor)?.ActionName;

            _services.Chronometer.StepStart("ActionFilter", "Action: " + area + controller + action);
        }

        public void OnActionExecuted(ActionExecutedContext filterContext)
        {
            if (!_profilerSettings.Value.EnableMiniProfilerInPublicStore)
                return;

            if (!filterContext.Result.IsHtmlViewResult())
                _services.Chronometer.StepStop("ActionFilter");
        }

        public void OnResultExecuting(ResultExecutingContext filterContext)
        {
            if (!_profilerSettings.Value.EnableMiniProfilerInPublicStore)
                return;

            // should only run on a full view rendering result
            if (!filterContext.Result.IsHtmlViewResult())
                return;

            if (!ShouldProfile())
                return;

            string viewName = (filterContext.Result as ViewResult)?.ViewName ?? (filterContext.Result as PartialViewResult)?.ViewName;
            if (viewName.IsEmpty())
            {
                viewName = (filterContext.RouteData.Values["action"] as string).EmptyNull();
            }

            _services.Chronometer.StepStart("ResultFilter", string.Format("{0}: {1}", filterContext.Result is PartialViewResult ? "Partial" : "View", viewName));

            // Once per page, not once per child action.
            if (!filterContext.IsChildAction())
            {
                _widgetProvider.Value.RegisterAction(
                    "head_html_tag",
                    "MiniProfiler",
                    "DevTools",
                    new { area = "SmartStore.DevTools" });
            }
        }

        public void OnResultExecuted(ResultExecutedContext filterContext)
        {
            if (!_profilerSettings.Value.EnableMiniProfilerInPublicStore)
                return;

            // should only run on a full view rendering result
            if (!filterContext.Result.IsHtmlViewResult())
                return;

            if (!ShouldProfile())
                return;

            _services.Chronometer.StepStop("ResultFilter");
            _services.Chronometer.StepStop("ActionFilter");
        }

        private bool ShouldProfile()
        {
            if (_mobileDeviceHelper.Value.IsMobileDevice())
                return false;

            // Admins only. Request.IsLocal is not a safe gate: behind a local reverse proxy every visitor is on loopback.
            return _services.WorkContext.CurrentCustomer.IsAdmin();
        }
    }
}
