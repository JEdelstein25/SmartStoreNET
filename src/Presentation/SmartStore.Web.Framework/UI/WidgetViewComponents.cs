using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using SmartStore.Core;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// Renders the widgets of a widget zone (<c>Html.Widget(zone)</c>). Replaces the <c>WidgetController.WidgetsByZone</c> child action.
    /// </summary>
    public class WidgetsByZoneViewComponent : ViewComponent
    {
        public async Task<IViewComponentResult> InvokeAsync(WidgetZoneModel zoneModel, object model)
        {
            var content = new HtmlContentBuilder();

            if (zoneModel?.Widgets != null)
            {
                foreach (var widget in zoneModel.Widgets)
                {
                    content.AppendHtml(await widget.InvokeAsync(ViewContext));
                }
            }

            return new HtmlContentViewComponentResult(content);
        }
    }

    /// <summary>
    /// Renders the widgets that plugins added to a tab strip (<see cref="Events.TabStripCreated"/>), which are in the view data under
    /// <paramref name="viewDataKey"/>. Replaces the <c>WidgetController.TabWidgets</c> child action.
    /// </summary>
    public class TabWidgetsViewComponent : ViewComponent
    {
        public async Task<IViewComponentResult> InvokeAsync(object model, string viewDataKey)
        {
            var content = new HtmlContentBuilder();

            if (ViewData[viewDataKey] is IEnumerable<RouteInfo> widgets)
            {
                foreach (var widget in widgets)
                {
                    content.AppendHtml(await ViewContext.InvokeChildActionAsync(widget.Action, widget.Controller, widget.RouteValues));
                }
            }

            return new HtmlContentViewComponentResult(content);
        }
    }
}
