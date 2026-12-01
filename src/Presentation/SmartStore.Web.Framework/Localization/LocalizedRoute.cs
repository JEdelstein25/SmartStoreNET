using System;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Localization;

namespace SmartStore.Web.Framework.Localization
{
    /// <summary>
    /// Language-prefixed routes ("SEO friendly URLs with multiple languages"). A localized route is mapped twice
    /// (<see cref="LocalizedRouteExtensions.MapLocalizedRoute"/>): once as <c>{culture:seocode}/{pattern}</c> and once as <c>{pattern}</c>,
    /// both under the same route name. Matching puts the language SEO code in the <see cref="CultureKey"/> route value;
    /// link generation takes it from the current request (<see cref="Routing.LocalizedLinkGenerator"/>), so links keep the current language.
    /// </summary>
    public static class LocalizedRoute
    {
        /// <summary>
        /// The route value that holds the language SEO code of a localized URL, e.g. "de" for "/de/cart".
        /// </summary>
        public const string CultureKey = "culture";

        /// <summary>
        /// The name of the route constraint for <see cref="CultureKey"/> (<see cref="SeoCodeRouteConstraint"/>).
        /// </summary>
        public const string SeoCodeConstraintName = "seocode";

        /// <summary>
        /// <see cref="HttpContext.Items"/> key of the SEO code to use in generated links instead of the requested one:
        /// set by <see cref="LanguageSeoCodeAttribute"/> when the requested language does not exist, empty to strip it.
        /// </summary>
        public const string SeoCodeReplacementKey = "SeoCodeReplacement";

        internal const string IsLocalizedRequestKey = "sm.IsLocalizedRoute";

        private static readonly ConcurrentDictionary<string, bool> _routeNames = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private static bool? _seoFriendlyUrlsForLanguagesEnabled;

        /// <summary>
        /// Gets a value indicating whether the route with the given name has a language-prefixed variant.
        /// </summary>
        public static bool IsLocalizedRouteName(string routeName)
        {
            return routeName != null && _routeNames.ContainsKey(routeName);
        }

        internal static void AddRouteName(string routeName)
        {
            if (routeName.HasValue())
            {
                _routeNames[routeName] = true;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the current request was routed through a localized route (formerly <c>RouteData.Route is LocalizedRoute</c>).
        /// </summary>
        public static bool IsLocalizedRequest(HttpContext httpContext)
        {
            if (httpContext == null)
                return false;

            return httpContext.GetEndpoint()?.Metadata.GetMetadata<LocalizedRouteMetadata>() != null
                || httpContext.Items.ContainsKey(IsLocalizedRequestKey);
        }

        public static bool SeoFriendlyUrlsForLanguagesEnabled(HttpContext httpContext)
        {
            if (_seoFriendlyUrlsForLanguagesEnabled == null)
            {
                var settings = httpContext?.RequestServices?.GetService<LocalizationSettings>();
                if (settings == null)
                {
                    return false;
                }

                _seoFriendlyUrlsForLanguagesEnabled = settings.SeoFriendlyUrlsForLanguagesEnabled;
            }

            return _seoFriendlyUrlsForLanguagesEnabled.Value;
        }

        public static void ClearSeoFriendlyUrlsCachedValue()
        {
            _seoFriendlyUrlsForLanguagesEnabled = null;
        }
    }

    /// <summary>
    /// Marks the endpoints of a localized route.
    /// </summary>
    public sealed class LocalizedRouteMetadata
    {
        public static readonly LocalizedRouteMetadata Instance = new LocalizedRouteMetadata();
    }

    /// <summary>
    /// Matches a language SEO code (a valid culture code) when SEO friendly URLs for languages are enabled. Registered as "seocode".
    /// </summary>
    public class SeoCodeRouteConstraint : IRouteConstraint
    {
        public bool Match(HttpContext httpContext, IRouter route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection)
        {
            if (!values.TryGetValue(routeKey, out var value) || !(value is string seoCode) || seoCode.IsEmpty())
                return false;

            if (!LocalizationHelper.IsValidCultureCode(seoCode))
                return false;

            if (routeDirection == RouteDirection.UrlGeneration)
                return true;

            return DataSettings.DatabaseIsInstalled() && LocalizedRoute.SeoFriendlyUrlsForLanguagesEnabled(httpContext);
        }
    }
}
