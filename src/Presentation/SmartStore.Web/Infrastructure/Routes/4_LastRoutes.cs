using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Routing;
using SmartStore.Web.Framework.Seo;

namespace SmartStore.Web.Infrastructure
{
    public partial class GenericPathRoutes : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            // Inner routes from GenericPathRoute solely needed for URL creation, NOT for route matching.
            routes.MapGenericPathUrls();
        }

        public int Priority { get; } = int.MinValue + 50;
    }

    public partial class LastRoute : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            // Reached only when the SEO slug route rejects a path (for example before the database is installed).
            routes.MapLocalizedRoute("PageNotFound",
                "{*path}",
                new { controller = "Error", action = "NotFound" });
        }

        public int Priority { get; } = int.MinValue;
    }
}
