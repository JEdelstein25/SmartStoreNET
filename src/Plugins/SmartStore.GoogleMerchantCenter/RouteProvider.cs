using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.GoogleMerchantCenter
{
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapAreaControllerRoute("SmartStore.GoogleMerchantCenter",
                GoogleMerchantCenterFeedPlugin.SystemName,
                "Plugins/SmartStore.GoogleMerchantCenter/{action=Configure}",
                new { controller = "FeedGoogleMerchantCenter" });
        }

        public int Priority => 0;
    }
}
