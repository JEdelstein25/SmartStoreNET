using System.Text.Encodings.Web;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// Renders a menu by running its template action (by default <c>MenuController.Menu</c>) as a child action.
    /// </summary>
    public class MenuRenderer : ComponentRenderer<Menu>
    {
        protected override void WriteHtmlCore(HtmlTextWriter writer)
        {
            var route = Component.Route;

            var content = route != null
                ? HtmlHelper.Action(route.Action, route.Controller, route.RouteValues)
                : HtmlHelper.Action("Menu", "Menu", new { area = "", name = Component.Name, template = Component.Template });

            content.WriteTo(writer, HtmlEncoder.Default);
        }
    }
}
