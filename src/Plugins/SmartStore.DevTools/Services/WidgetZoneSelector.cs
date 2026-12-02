using System.Collections.Generic;
using System.Linq;
using SmartStore.Services;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.UI;

namespace SmartStore.DevTools.Services
{
    /// <summary>
    /// With "Display widget zones" on, every widget zone an admin's page renders shows its name instead of its widgets.
    /// In MVC 5, WidgetZoneFilter swapped the result of the WidgetsByZone child action for the plugin's view. Zones render
    /// through a view component now, which action filters do not reach, so this decorator swaps the zone's widgets instead.
    /// </summary>
    public class WidgetZoneSelector : IWidgetSelector
    {
        internal const string ViewsPath = "~/Plugins/SmartStore.DevTools/Views/DevTools/";

        private readonly IWidgetSelector _inner;
        private readonly ICommonServices _services;
        private readonly ProfilerSettings _profilerSettings;

        public WidgetZoneSelector(IWidgetSelector inner, ICommonServices services, ProfilerSettings profilerSettings)
        {
            _inner = inner;
            _services = services;
            _profilerSettings = profilerSettings;
        }

        public IEnumerable<WidgetInfo> GetWidgets(string widgetZone, object model)
        {
            // Admins only. Request.IsLocal is not a safe gate: behind a local reverse proxy every visitor is on loopback.
            if (_profilerSettings.DisplayWidgetZones && _services.WorkContext.CurrentCustomer.IsAdmin())
            {
                // The other DevTools overlays, such as the machine name, stay: in MVC 5 the swap hid them when both settings were on.
                var overlays = (_inner.GetWidgets(widgetZone, model) ?? Enumerable.Empty<WidgetInfo>())
                    .Where(x => x is PartialViewWidget partial && partial.PartialName.StartsWith(ViewsPath));

                return overlays.Prepend(new PartialViewWidget(ViewsPath + "WidgetZone.cshtml", widgetZone)).ToList();
            }

            return _inner.GetWidgets(widgetZone, model);
        }
    }
}
