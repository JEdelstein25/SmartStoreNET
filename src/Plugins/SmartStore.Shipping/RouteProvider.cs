using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Shipping
{
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapAreaControllerRoute("SmartStore.Shipping.ByTotal",
                "SmartStore.Shipping",
                "Plugins/ShippingByTotal/{action=Configure}",
                new { controller = "ByTotal" });

            routes.MapAreaControllerRoute("SmartStore.Shipping.FixedRate",
                "SmartStore.Shipping",
                "Plugins/FixedRate/{action=Configure}",
                new { controller = "FixedRate" });
        }

        public int Priority => 0;
    }
}
