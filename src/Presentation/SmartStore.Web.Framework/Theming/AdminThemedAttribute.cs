using System;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;

namespace SmartStore.Web.Framework.Theming
{
    /// <summary>
    /// Instructs the view engine to additionally search in the admin area for views.
    /// </summary>
    /// <remarks>
    /// The "admin area" corresponds to the <c>~/Administration</c> base folder.
    /// This attribute is useful in plugins - which usually are areas on its own - where views
    /// should be rendered as part of the admin backend.
    /// Without this attribute the view resolver would directly fallback to the default nameless area
    /// when a view could not be resolved from within the plugin area.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public class AdminThemedAttribute : Attribute, IResultFilter
    {
        /// <summary>
        /// The route data token that tells <see cref="ThemeViewLocationExpander"/> to search the admin views.
        /// </summary>
        public const string ExtraAreaViewLocationsKey = "ExtraAreaViewLocations";

        /// <summary>
        /// The admin view locations ({0}: view, {1}: controller, without extension).
        /// </summary>
        public readonly static string[] ExtraAreaViewLocations = new string[]
        {
            "/Administration/Views/{1}/{0}",
            "/Administration/Views/Shared/{0}"
        };

        public virtual void OnResultExecuting(ResultExecutingContext filterContext)
        {
            if (filterContext?.Result == null)
                return;

            if (!filterContext.Result.IsHtmlViewResult())
                return;

            var httpContext = filterContext.HttpContext;
            if (httpContext.Response.StatusCode < 300)
            {
                var isNonAdmin = httpContext.GetItem<bool>("IsNonAdmin", forceCreation: false);
                if (!isNonAdmin)
                {
                    // Add extra view location formats to all view results (even the partial ones)
                    filterContext.RouteData.DataTokens[ExtraAreaViewLocationsKey] = ExtraAreaViewLocations;

                    // ASP.NET Core has no child actions, so every view result is a main request.
                    httpContext.RequestServices.GetRequiredService<IWorkContext>().IsAdmin = true;
                }
            }
        }

        public virtual void OnResultExecuted(ResultExecutedContext filterContext)
        {
        }
    }
}
