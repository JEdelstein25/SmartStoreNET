using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.DevTools
{
    public class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapAreaControllerRoute("SmartStore.DevTools",
                "SmartStore.DevTools",
                "Plugin/SmartStore.DevTools/{action=Configure}/{id?}",
                new { controller = "DevTools" });

            //routes.MapAreaControllerRoute("SmartStore.DevTools.MyCheckout",
            //	"SmartStore.DevTools",
            //	"MyCheckout/{action=MyBillingAddress}",
            //	new { controller = "MyCheckout" });
        }

        public int Priority => 0;
    }
}
