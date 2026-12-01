using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.OfflinePayment
{
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapAreaControllerRoute("SmartStore.OfflinePayment",
                "SmartStore.OfflinePayment",
                "Plugins/SmartStore.OfflinePayment/{action=Index}",
                new { controller = "OfflinePayment" });
        }

        public int Priority => 0;
    }
}
