using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using SmartStore.Collections;
using SmartStore.Core.Infrastructure;

namespace SmartStore.Web.Framework
{
    /// <summary>
    /// What remains of the MVC 5 <c>SmartUrlRoutingModule</c>. Its SameSite cookie handling moved to the cookie policy (#150);
    /// plugins add middleware instead of request lifecycle event handlers (<c>RegisterAction</c>).
    /// </summary>
    public static class SmartUrlRoutingModule
    {
        private static readonly ICollection<RoutablePath> _routes =
            new SyncedCollection<RoutablePath>(new List<RoutablePath>()) { ReadLockFree = true };

        /// <summary>
        /// Registers a path pattern for dynamically served, physically non-existent static files.
        /// </summary>
        /// <param name="path">The app relative path to handle (regular expression, e.g. <c>/sitemap.xml</c> or <c>/mini-profiler-resources/(.*)</c>)</param>
        /// <param name="verb">The http method constraint (regular expression, e.g. <c>GET|POST</c>)</param>
        /// <remarks>
        /// On ASP.NET Core every request that the static file middleware does not serve reaches routing, so registering is no longer
        /// needed for the path to be routed. <see cref="HasMatchingPathHandler"/> still answers whether a path is served this way.
        /// </remarks>
        public static void RegisterRoutablePath(string path, string verb = ".*")
        {
            Guard.NotEmpty(path, nameof(path));

            if (path.IsWebUrl())
            {
                throw new ArgumentException("Only relative paths are allowed.", "path");
            }

            var rgPath = new Regex(path, RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var rgVerb = new Regex(verb, RegexOptions.CultureInvariant | RegexOptions.Singleline | RegexOptions.Compiled | RegexOptions.IgnoreCase);

            _routes.Add(new RoutablePath { PathPattern = rgPath, HttpMethodPattern = rgVerb });
        }

        public static bool HasMatchingPathHandler(string path, string method = "GET")
        {
            Guard.NotEmpty(path, nameof(path));
            Guard.NotEmpty(method, nameof(method));

            foreach (var route in _routes)
            {
                if (route.PathPattern.IsMatch(path) && route.HttpMethodPattern.IsMatch(method))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Adds <see cref="SmartUrlRoutingMiddleware"/>. Call it before <c>UseRouting</c>.
        /// </summary>
        public static IApplicationBuilder UseSmartUrlRouting(this IApplicationBuilder app)
        {
            return app.UseMiddleware<SmartUrlRoutingMiddleware>();
        }

        private class RoutablePath
        {
            public Regex PathPattern { get; set; }
            public Regex HttpMethodPattern { get; set; }
        }
    }

    /// <summary>
    /// Sets the engine to its fully initialized state on the very first request, as the MVC 5 module's <c>Init</c> did.
    /// </summary>
    public class SmartUrlRoutingMiddleware
    {
        private readonly RequestDelegate _next;

        public SmartUrlRoutingMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public Task Invoke(HttpContext context)
        {
            var engine = EngineContext.Current;
            if (!engine.IsFullyInitialized)
            {
                engine.IsFullyInitialized = true;
            }

            return _next(context);
        }
    }
}
