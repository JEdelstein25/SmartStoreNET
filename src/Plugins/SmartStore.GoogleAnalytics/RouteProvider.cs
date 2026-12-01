using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.GoogleAnalytics
{
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapAreaControllerRoute("SmartStore.GoogleAnalytics",
                "SmartStore.GoogleAnalytics",
                "Plugins/SmartStore.GoogleAnalytics/{action=Configure}",
                new { controller = "WidgetsGoogleAnalytics" });
        }

        public int Priority => 0;
    }
}
