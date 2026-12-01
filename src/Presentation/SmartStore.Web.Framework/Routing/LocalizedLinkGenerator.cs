using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Localization;

namespace SmartStore.Web.Framework.Routing
{
    /// <summary>
    /// Decorates the host's <see cref="LinkGenerator"/> so that links generated during a localized request ("/de/...") keep its
    /// language SEO code, as MVC 5's <c>LocalizedRoute.GetVirtualPath</c> did. Covers services (<c>GetPathByRouteValues</c>) and <c>IUrlHelper</c>.
    /// </summary>
    /// <remarks>
    /// Endpoint routing drops all ambient values once a link targets another controller or action, the culture with them.
    /// So the culture becomes an explicit value for named localized routes (both variants have the parameter),
    /// and for other routes the only ambient value kept besides the controller and action, so routes without the parameter
    /// ignore it instead of putting it in the query string. An explicit culture value, even empty, wins.
    /// </remarks>
    public class LocalizedLinkGenerator : LinkGenerator
    {
        private static readonly string[] _requiredKeys = { "area", "controller", "action" };

        private readonly LinkGenerator _inner;

        public LocalizedLinkGenerator(LinkGenerator inner)
        {
            _inner = inner;
        }

        public override string GetPathByAddress<TAddress>(HttpContext httpContext, TAddress address, RouteValueDictionary values, RouteValueDictionary ambientValues = null, PathString? pathBase = null, FragmentString fragment = default, LinkOptions options = null)
        {
            Localize(httpContext, address, ref values, ref ambientValues);
            return _inner.GetPathByAddress(httpContext, address, values, ambientValues, pathBase, fragment, options);
        }

        public override string GetUriByAddress<TAddress>(HttpContext httpContext, TAddress address, RouteValueDictionary values, RouteValueDictionary ambientValues = null, string scheme = null, HostString? host = null, PathString? pathBase = null, FragmentString fragment = default, LinkOptions options = null)
        {
            Localize(httpContext, address, ref values, ref ambientValues);
            return _inner.GetUriByAddress(httpContext, address, values, ambientValues, scheme, host, pathBase, fragment, options);
        }

        public override string GetPathByAddress<TAddress>(TAddress address, RouteValueDictionary values, PathString pathBase = default, FragmentString fragment = default, LinkOptions options = null)
        {
            return _inner.GetPathByAddress(address, values, pathBase, fragment, options);
        }

        public override string GetUriByAddress<TAddress>(TAddress address, RouteValueDictionary values, string scheme, HostString host, PathString pathBase = default, FragmentString fragment = default, LinkOptions options = null)
        {
            return _inner.GetUriByAddress(address, values, scheme, host, pathBase, fragment, options);
        }

        private static void Localize<TAddress>(HttpContext httpContext, TAddress address, ref RouteValueDictionary values, ref RouteValueDictionary ambientValues)
        {
            values ??= new RouteValueDictionary();

            if (values.ContainsKey(LocalizedRoute.CultureKey))
                return;

            var culture = httpContext?.Items[LocalizedRoute.SeoCodeReplacementKey] as string;
            if (culture == null && (ambientValues == null || !ambientValues.TryGetValue(LocalizedRoute.CultureKey, out var ambientCulture) || (culture = ambientCulture as string).IsEmpty()))
                return;

            if (address is RouteValuesAddress routeAddress && LocalizedRoute.IsLocalizedRouteName(routeAddress.RouteName))
            {
                values = new RouteValueDictionary(values) { [LocalizedRoute.CultureKey] = culture };
                return;
            }

            if (culture.IsEmpty())
            {
                // Strip: the localized variants need the culture, so the neutral ones generate.
                if (ambientValues != null)
                {
                    ambientValues = new RouteValueDictionary(ambientValues);
                    ambientValues.Remove(LocalizedRoute.CultureKey);
                }

                return;
            }

            if (ambientValues == null || !TargetsOtherAction(values, ambientValues))
            {
                if (ambientValues == null || !Equals(ambientValues[LocalizedRoute.CultureKey], culture))
                {
                    ambientValues = new RouteValueDictionary(ambientValues) { [LocalizedRoute.CultureKey] = culture };
                }

                return;
            }

            var localizedAmbientValues = new RouteValueDictionary { [LocalizedRoute.CultureKey] = culture };
            foreach (var key in _requiredKeys)
            {
                if (values.TryGetValue(key, out var value) || ambientValues.TryGetValue(key, out value))
                {
                    localizedAmbientValues[key] = value;
                }
            }

            ambientValues = localizedAmbientValues;
        }

        private static bool TargetsOtherAction(RouteValueDictionary values, RouteValueDictionary ambientValues)
        {
            foreach (var key in _requiredKeys)
            {
                if (values.TryGetValue(key, out var value) && value != null &&
                    !string.Equals(value.ToString(), ambientValues[key]?.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
