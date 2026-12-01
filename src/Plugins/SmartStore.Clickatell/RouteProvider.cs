using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Clickatell
{
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapAreaControllerRoute("SmartStore.Clickatell",
                ClickatellSmsProvider.SystemName,
                "Plugins/SmartStore.Clickatell/{action=Configure}",
                new { controller = "SmsClickatell" });
        }

        public int Priority => 0;
    }
}
