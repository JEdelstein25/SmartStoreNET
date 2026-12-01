using System.Linq;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Seo;

namespace SmartStore.Web.Framework.Routing
{
    public static class SmartRoutingServiceCollectionExtensions
    {
        /// <summary>
        /// Adds what localized routes and SEO slug routes need: the "seocode" route constraint, lowercase URLs (as the MVC 5 route table),
        /// <see cref="GenericPathRouteTransformer"/>, and <see cref="LocalizedLinkGenerator"/> around the host's link generator.
        /// </summary>
        public static IServiceCollection AddSmartRouting(this IServiceCollection services)
        {
            services.AddRouting(o =>
            {
                o.ConstraintMap[LocalizedRoute.SeoCodeConstraintName] = typeof(SeoCodeRouteConstraint);
                o.LowercaseUrls = true;
            });

            services.AddScoped<GenericPathRouteTransformer>();

            // Decorate the registered link generator once.
            var inner = services.LastOrDefault(x => x.ServiceType == typeof(LinkGenerator));
            if (inner?.ImplementationType != null)
            {
                services.Remove(inner);
                services.Add(ServiceDescriptor.Describe(inner.ImplementationType, inner.ImplementationType, inner.Lifetime));
                services.AddSingleton<LinkGenerator>(sp => new LocalizedLinkGenerator((LinkGenerator)sp.GetRequiredService(inner.ImplementationType)));
            }

            return services;
        }
    }
}
