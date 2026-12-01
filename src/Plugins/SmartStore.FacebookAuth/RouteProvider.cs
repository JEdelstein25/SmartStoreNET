using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.FacebookAuth
{
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            // Plugins/SmartStore.FacebookAuth/logincallback/ is handled by the Facebook authentication handler, not by an action.
            routes.MapAreaControllerRoute("SmartStore.FacebookAuth",
                "SmartStore.FacebookAuth",
                "Plugins/SmartStore.FacebookAuth/{action=Index}",
                new { controller = "ExternalAuthFacebook" });
        }

        public int Priority => 0;
    }
}
