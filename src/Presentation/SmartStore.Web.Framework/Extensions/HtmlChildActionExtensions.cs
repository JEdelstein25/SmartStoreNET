using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework
{
    /// <summary>
    /// MVC 5's <c>Html.Action</c> and <c>Html.RenderAction</c> on ASP.NET Core: run a controller action in-process as a child action
    /// (see <see cref="ChildActionExtensions.InvokeChildActionAsync"/>) and output its HTML. Views keep their MVC 5 calls; prefer
    /// <c>@await Html.ActionAsync(...)</c>, which does not block a thread, or move the child action to a view component.
    /// </summary>
    public static class HtmlChildActionExtensions
    {
        public static Task<IHtmlContent> ActionAsync(this IHtmlHelper helper, string actionName)
            => helper.ActionAsync(actionName, null, null);

        public static Task<IHtmlContent> ActionAsync(this IHtmlHelper helper, string actionName, object routeValues)
            => helper.ActionAsync(actionName, null, routeValues);

        public static Task<IHtmlContent> ActionAsync(this IHtmlHelper helper, string actionName, string controllerName)
            => helper.ActionAsync(actionName, controllerName, null);

        public static Task<IHtmlContent> ActionAsync(this IHtmlHelper helper, string actionName, string controllerName, object routeValues)
        {
            return helper.ViewContext.InvokeChildActionAsync(actionName, controllerName, ToRouteValues(routeValues));
        }

        /// <summary>
        /// Runs the action now and returns its HTML, as in MVC 5. Blocks until the action has rendered, like <c>Html.Partial</c>.
        /// </summary>
        public static IHtmlContent Action(this IHtmlHelper helper, string actionName)
        {
            return helper.Action(actionName, null, null);
        }

        public static IHtmlContent Action(this IHtmlHelper helper, string actionName, object routeValues)
        {
            return helper.Action(actionName, null, routeValues);
        }

        public static IHtmlContent Action(this IHtmlHelper helper, string actionName, string controllerName)
        {
            return helper.Action(actionName, controllerName, null);
        }

        public static IHtmlContent Action(this IHtmlHelper helper, string actionName, string controllerName, object routeValues)
        {
            return helper.ActionAsync(actionName, controllerName, routeValues).GetAwaiter().GetResult();
        }

        public static void RenderAction(this IHtmlHelper helper, string actionName)
        {
            helper.RenderAction(actionName, null, null);
        }

        public static void RenderAction(this IHtmlHelper helper, string actionName, object routeValues)
        {
            helper.RenderAction(actionName, null, routeValues);
        }

        public static void RenderAction(this IHtmlHelper helper, string actionName, string controllerName)
        {
            helper.RenderAction(actionName, controllerName, null);
        }

        public static void RenderAction(this IHtmlHelper helper, string actionName, string controllerName, object routeValues)
        {
            helper.Action(actionName, controllerName, routeValues).WriteTo(helper.ViewContext.Writer, HtmlEncoder.Default);
        }

        public static Task RenderActionAsync(this IHtmlHelper helper, string actionName)
            => helper.RenderActionAsync(actionName, null, null);

        public static Task RenderActionAsync(this IHtmlHelper helper, string actionName, object routeValues)
            => helper.RenderActionAsync(actionName, null, routeValues);

        public static Task RenderActionAsync(this IHtmlHelper helper, string actionName, string controllerName)
            => helper.RenderActionAsync(actionName, controllerName, null);

        public static async Task RenderActionAsync(this IHtmlHelper helper, string actionName, string controllerName, object routeValues)
        {
            var content = await helper.ActionAsync(actionName, controllerName, routeValues);
            content.WriteTo(helper.ViewContext.Writer, HtmlEncoder.Default);
        }

        /// <summary>
        /// Renders one widget: a route widget (<see cref="WidgetRouteInfo"/>), a view component (<see cref="ComponentWidget"/>)
        /// or a partial view (<see cref="PartialViewWidget"/>).
        /// </summary>
        public static Task<IHtmlContent> WidgetAsync(this IHtmlHelper helper, WidgetInfo widget)
        {
            Guard.NotNull(widget, nameof(widget));
            return widget.InvokeAsync(helper.ViewContext);
        }

        private static RouteValueDictionary ToRouteValues(object routeValues)
        {
            return routeValues as RouteValueDictionary ?? new RouteValueDictionary(routeValues);
        }
    }
}
