using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.ShippingByWeight
{
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapAreaControllerRoute("SmartStore.ShippingByWeight",
                "SmartStore.ShippingByWeight",
                "Plugins/ShippingByWeight/{action=Configure}",
                new { controller = "ShippingByWeight" });
        }

        public int Priority => 0;
    }
}
