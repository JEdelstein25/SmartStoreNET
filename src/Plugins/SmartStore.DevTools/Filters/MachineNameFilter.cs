using Microsoft.AspNetCore.Mvc.Filters;
using SmartStore.DevTools.Services;
using SmartStore.Services;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.UI;

namespace SmartStore.DevTools.Filters
{
    public class MachineNameFilter : IResultFilter
    {
        private readonly ICommonServices _services;
        private readonly IWidgetProvider _widgetProvider;
        private readonly ProfilerSettings _profilerSettings;

        public MachineNameFilter(
            ICommonServices services,
            IWidgetProvider widgetProvider,
            ProfilerSettings profilerSettings)
        {
            _services = services;
            _widgetProvider = widgetProvider;
            _profilerSettings = profilerSettings;
        }

        public void OnResultExecuting(ResultExecutingContext filterContext)
        {
            if (!_profilerSettings.DisplayMachineName)
                return;

            if (filterContext.IsChildAction())
                return;

            // should only run on a full view rendering result or HTML ContentResult
            if (!filterContext.Result.IsHtmlViewResult())
                return;

            // Admins only. Request.IsLocal is not a safe gate: behind a local reverse proxy every visitor is on loopback.
            if (!_services.WorkContext.CurrentCustomer.IsAdmin())
                return;

            _widgetProvider.RegisterWidget(
                new[] { "body_end_html_tag_before", "admin_content_after" },
                new PartialViewWidget(WidgetZoneSelector.ViewsPath + "MachineName.cshtml", _services.ApplicationEnvironment.EnvironmentIdentifier));
        }

        public void OnResultExecuted(ResultExecutedContext filterContext)
        {
        }
    }
}
