using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Localization;

namespace SmartStore.Web.Framework.Seo
{
    public static class GenericPathRouteExtensions
    {
        /// <summary>
        /// Maps the catch-all SEO slug route, with and without a language SEO code: "/some-slug" and "/de/some-slug".
        /// Map it after the other routes, as it matches any path.
        /// </summary>
        public static void MapGenericPathRoute(this IEndpointRouteBuilder routes)
        {
            Guard.NotNull(routes, nameof(routes));

            var slug = "{**" + GenericPathRoute.SlugKey + "}";
            routes.MapDynamicControllerRoute<GenericPathRouteTransformer>("{" + LocalizedRoute.CultureKey + ":" + LocalizedRoute.SeoCodeConstraintName + "}/" + slug);
            routes.MapDynamicControllerRoute<GenericPathRouteTransformer>(slug);
        }

        /// <summary>
        /// Maps a localized route per registered <see cref="GenericPath"/>, named after its entity, that only generates links
        /// (e.g. <c>Url.RouteUrl("Product", new { SeName })</c>); the slug route matches them.
        /// </summary>
        public static void MapGenericPathUrls(this IEndpointRouteBuilder routes)
        {
            Guard.NotNull(routes, nameof(routes));

            foreach (var path in GenericPathRoute.Paths)
            {
                routes.MapLocalizedRoute(path.EntityName, path.Pattern ?? "{SeName}", new { controller = path.Controller, action = path.Action })
                    .WithMetadata(new SuppressMatchingMetadata());
            }
        }
    }
}
