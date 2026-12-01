using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Tax
{
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapAreaControllerRoute("SmartStore.Tax.FixedRate",
                "SmartStore.Tax",
                "Plugins/SmartStore.Tax/FixedRate/{action}",
                new { controller = "TaxFixedRate", action = "Configure" });

            routes.MapAreaControllerRoute("SmartStore.Tax.ByRegion",
                "SmartStore.Tax",
                "Plugins/SmartStore.Tax/ByRegion/{action}",
                new { controller = "TaxByRegion", action = "Configure" });
        }

        public int Priority => 0;
    }
}
