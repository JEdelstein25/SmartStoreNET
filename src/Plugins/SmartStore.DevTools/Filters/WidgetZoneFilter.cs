using Microsoft.AspNetCore.Mvc.Filters;
using SmartStore.Core.Caching;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.DevTools.Filters
{
    /// <summary>
    /// Keeps pages that show the widget zone overlay out of the output cache. <see cref="Services.WidgetZoneSelector"/> renders the overlay.
    /// </summary>
    public class WidgetZoneFilter : IActionFilter
    {
        private readonly ProfilerSettings _profilerSettings;
        private readonly IDisplayControl _displayControl;

        public WidgetZoneFilter(ProfilerSettings profilerSettings, IDisplayControl displayControl)
        {
            _profilerSettings = profilerSettings;
            _displayControl = displayControl;
        }

        public void OnActionExecuting(ActionExecutingContext filterContext)
        {
            if (filterContext.IsChildAction())
                return;

            if (!_profilerSettings.DisplayWidgetZones)
                return;

            _displayControl.MarkRequestAsUncacheable();
        }

        public void OnActionExecuted(ActionExecutedContext filterContext)
        {
        }
    }
}
