using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using SmartStore.Collections;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Services.Seo;
using SmartStore.Web.Framework.Localization;

namespace SmartStore.Web.Framework.Seo
{
    /// <summary>
    /// The registry of SEO slug handlers (<see cref="GenericPath"/>) and URL prefixes that <see cref="GenericPathRouteTransformer"/> resolves slugs with.
    /// </summary>
    public static class GenericPathRoute
    {
        internal const string SlugKey = "generic_se_name";

        /// <summary>
        /// <see cref="HttpContext.Items"/> key of the <see cref="Core.Domain.Seo.UrlRecord"/> a slug resolved to (formerly the "UrlRecord" route data token).
        /// </summary>
        public const string UrlRecordKey = "UrlRecord";

        // Key = Prefix, Value = EntityType
        private static readonly Multimap<string, string> _urlPrefixes = new Multimap<string, string>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, GenericPath> _paths = new Dictionary<string, GenericPath>(StringComparer.OrdinalIgnoreCase);

        public static void RegisterPaths(params GenericPath[] paths)
        {
            foreach (var path in paths)
            {
                if (path.EntityName.IsEmpty())
                {
                    throw new ArgumentException($"'{nameof(path)}.{nameof(path.EntityName)}' is required.", nameof(paths));
                }

                if (path.IdParamName.IsEmpty())
                {
                    throw new ArgumentException($"'{nameof(path)}.{nameof(path.IdParamName)}' is required.", nameof(paths));
                }

                if (path.Controller.IsEmpty() || path.Action.IsEmpty())
                {
                    throw new ArgumentException($"'{nameof(path)}.{nameof(path.Controller)}' and '{nameof(path)}.{nameof(path.Action)}' are required.", nameof(paths));
                }

                _paths[path.EntityName] = path;
            }
        }

        public static IEnumerable<GenericPath> Paths { get; } = _paths.Values.OrderBy(x => x.Order);

        public static void RegisterUrlPrefix(string prefix, params string[] entityNames)
        {
            Guard.NotEmpty(prefix, nameof(prefix));

            _urlPrefixes.AddRange(prefix, entityNames);
        }

        public static string GetUrlPrefixFor(string entityName)
        {
            Guard.NotEmpty(entityName, nameof(entityName));

            if (_urlPrefixes.Count == 0)
                return null;

            return _urlPrefixes.FirstOrDefault(x => x.Value.Contains(entityName, StringComparer.OrdinalIgnoreCase)).Key;
        }

        internal static bool TryGetPath(string entityName, out GenericPath path)
        {
            return _paths.TryGetValue(entityName, out path);
        }

        internal static bool TryResolveUrlPrefix(string slug, out string urlPrefix, out string actualSlug, out ICollection<string> entityNames)
        {
            urlPrefix = null;
            actualSlug = null;
            entityNames = null;

            if (_urlPrefixes.Count > 0)
            {
                var firstSepIndex = slug.IndexOf('/');
                if (firstSepIndex > 0)
                {
                    var prefix = slug.Substring(0, firstSepIndex);
                    if (_urlPrefixes.ContainsKey(prefix))
                    {
                        urlPrefix = prefix;
                        entityNames = _urlPrefixes[prefix];
                        actualSlug = slug.Substring(prefix.Length + 1);
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Resolves an SEO slug ("/some-slug", "/de/some-slug") to the controller action of its entity (<see cref="GenericPath"/>),
    /// redirects an inactive slug to the active one, and routes unknown slugs to Error/NotFound.
    /// Mapped by <see cref="GenericPathRouteExtensions.MapGenericPathRoute"/>.
    /// </summary>
    public class GenericPathRouteTransformer : DynamicRouteValueTransformer
    {
        private const string RedirectKey = "sm.GenericPathRedirect";

        private readonly IUrlRecordService _urlRecordService;
        private readonly IWebHelper _webHelper;

        public GenericPathRouteTransformer(IUrlRecordService urlRecordService, IWebHelper webHelper)
        {
            _urlRecordService = urlRecordService;
            _webHelper = webHelper;
        }

        public override ValueTask<RouteValueDictionary> TransformAsync(HttpContext httpContext, RouteValueDictionary values)
        {
            var slug = (values[GenericPathRoute.SlugKey] as string)?.TrimEnd('/', '\\');
            if (slug.IsEmpty() || !DataSettings.DatabaseIsInstalled())
            {
                return new ValueTask<RouteValueDictionary>((RouteValueDictionary)null);
            }

            // Slug routes are localized: LanguageSeoCodeAttribute applies to them.
            httpContext.Items[LocalizedRoute.IsLocalizedRequestKey] = true;

            var result = new RouteValueDictionary(values) { [GenericPathRoute.SlugKey] = slug };

            if (GenericPathRoute.TryResolveUrlPrefix(slug, out var urlPrefix, out var actualSlug, out var entityNames))
            {
                slug = actualSlug;
            }

            var urlRecord = _urlRecordService.GetBySlug(slug);
            if (urlRecord == null)
            {
                return NotFound(result);
            }

            if (!urlRecord.IsActive)
            {
                // URL record is not active. Let's find the latest one.
                var activeSlug = _urlRecordService.GetActiveSlug(urlRecord.EntityId, urlRecord.EntityName, urlRecord.LanguageId);
                if (activeSlug.IsEmpty())
                {
                    return NotFound(result);
                }

                if (urlPrefix.HasValue())
                {
                    activeSlug = urlPrefix + "/" + activeSlug;
                }

                if (values[LocalizedRoute.CultureKey] is string seoCode && seoCode.HasValue())
                {
                    activeSlug = seoCode + "/" + activeSlug;
                }

                // FilterAsync replaces the action with the redirect. The values must still select an action, or FilterAsync does not run.
                httpContext.Items[RedirectKey] = _webHelper.GetStoreLocation() + activeSlug;
                if (GenericPathRoute.TryGetPath(urlRecord.EntityName, out var redirectPath))
                {
                    result["controller"] = redirectPath.Controller;
                    result["action"] = redirectPath.Action;
                    return new ValueTask<RouteValueDictionary>(result);
                }

                return NotFound(result);
            }

            // Verify prefix matches any assigned entity name
            if (entityNames != null && !entityNames.Contains(urlRecord.EntityName, StringComparer.OrdinalIgnoreCase))
            {
                return NotFound(result);
            }

            if (!GenericPathRoute.TryGetPath(urlRecord.EntityName, out var path))
            {
                throw new SmartException(string.Format("Unsupported EntityName for UrlRecord: {0}", urlRecord.EntityName));
            }

            httpContext.Items[GenericPathRoute.UrlRecordKey] = urlRecord;

            result["SeName"] = slug;
            result["controller"] = path.Controller;
            result["action"] = path.Action;
            result[path.IdParamName] = urlRecord.EntityId;

            return new ValueTask<RouteValueDictionary>(result);
        }

        public override ValueTask<IReadOnlyList<Endpoint>> FilterAsync(HttpContext httpContext, RouteValueDictionary values, IReadOnlyList<Endpoint> endpoints)
        {
            if (httpContext.Items[RedirectKey] is string location)
            {
                var redirect = new Endpoint(
                    context =>
                    {
                        context.Response.Redirect(location, permanent: true);
                        return Task.CompletedTask;
                    },
                    EndpointMetadataCollection.Empty,
                    "Redirect to active slug");

                return new ValueTask<IReadOnlyList<Endpoint>>(new[] { redirect });
            }

            return new ValueTask<IReadOnlyList<Endpoint>>(endpoints);
        }

        private static ValueTask<RouteValueDictionary> NotFound(RouteValueDictionary values)
        {
            values["controller"] = "Error";
            values["action"] = "NotFound";

            return new ValueTask<RouteValueDictionary>(values);
        }
    }
}
