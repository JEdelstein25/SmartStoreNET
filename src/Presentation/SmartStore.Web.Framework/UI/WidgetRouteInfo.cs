using System.Threading.Tasks;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// A widget that runs a controller action as a child action, such as the route of <c>IWidget.GetDisplayWidgetRoute</c>.
    /// </summary>
    public partial class WidgetRouteInfo : WidgetInfo
    {
        public string ActionName { get; set; }
        public string ControllerName { get; set; }
        public RouteValueDictionary RouteValues { get; set; }

        public override Task<IHtmlContent> InvokeAsync(ViewContext viewContext)
        {
            return viewContext.InvokeChildActionAsync(ActionName, ControllerName, RouteValues);
        }
    }
}
