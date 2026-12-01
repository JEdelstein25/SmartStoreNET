using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Admin.Infrastructure
{
    public class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            // Matches only controllers in the Admin area (AdminMvcOptionsSetup puts SmartStore.Admin.Controllers there).
            routes.MapAreaControllerRoute(
                "Admin_default",
                "Admin",
                "Admin/{controller=Home}/{action=Index}/{id?}");
        }

        public int Priority => 1000;
    }
}
