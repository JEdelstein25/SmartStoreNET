using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace SmartStore.Web.Framework.Localization
{
    public static class LocalizedRouteExtensions
    {
        /// <summary>
        /// Maps a conventional controller route that also matches with a language SEO code in front, e.g. "/de/cart" and "/cart".
        /// Both variants share <paramref name="name"/>; generated links carry the SEO code of the current request.
        /// </summary>
        public static IEndpointConventionBuilder MapLocalizedRoute(this IEndpointRouteBuilder routes, string name, string pattern, object defaults = null, object constraints = null)
        {
            Guard.NotNull(routes, nameof(routes));
            Guard.NotNull(pattern, nameof(pattern));

            LocalizedRoute.AddRouteName(name);

            pattern = pattern.Trim('/');
            var localizedPattern = "{" + LocalizedRoute.CultureKey + ":" + LocalizedRoute.SeoCodeConstraintName + "}" + (pattern.Length > 0 ? "/" + pattern : string.Empty);

            // Mapped first, so it matches and generates before the variant without the SEO code.
            var localized = routes.MapControllerRoute(name, localizedPattern, defaults, constraints);
            var neutral = routes.MapControllerRoute(name, pattern, defaults, constraints);

            var builder = new CompositeConventionBuilder(localized, neutral);
            builder.WithMetadata(LocalizedRouteMetadata.Instance);
            return builder;
        }

        private class CompositeConventionBuilder : IEndpointConventionBuilder
        {
            private readonly IEndpointConventionBuilder[] _builders;

            public CompositeConventionBuilder(params IEndpointConventionBuilder[] builders)
            {
                _builders = builders;
            }

            public void Add(Action<EndpointBuilder> convention)
            {
                foreach (var builder in _builders)
                {
                    builder.Add(convention);
                }
            }
        }
    }
}
