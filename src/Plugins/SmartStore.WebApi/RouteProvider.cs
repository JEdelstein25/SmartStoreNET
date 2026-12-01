using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;
using SmartStore.Web.Framework.WebApi;

namespace SmartStore.WebApi
{
    /// <summary>
    /// The admin configuration page. The odata/v1 and api/v1 routes are attribute routes (WebApiStartup).
    /// </summary>
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapAreaControllerRoute("SmartStore.WebApi.Action",
                WebApiGlobal.PluginSystemName,
                "Plugins/SmartStore.WebApi/{action}",
                new { controller = "WebApi" });
        }

        public int Priority => 0;
    }
}
