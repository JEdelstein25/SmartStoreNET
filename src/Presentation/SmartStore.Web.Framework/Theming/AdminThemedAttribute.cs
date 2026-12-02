using System;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Web.Framework.Controllers;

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
            var isChildAction = filterContext.IsChildAction();

            // An error page (such as HandleExceptionFilter's Error or NotFound view) is not admin themed. Its view result applies its
            // status code only when it executes, after this filter. The response status of a child action is the page's, not the child's:
            // the admin views of a child, such as the preview tool on a storefront 404, are found on any page.
            var statusCode = (filterContext.Result as IStatusCodeActionResult)?.StatusCode ?? httpContext.Response.StatusCode;
            if (isChildAction || statusCode < 300)
            {
                var isNonAdmin = httpContext.GetItem<bool>("IsNonAdmin", forceCreation: false);
                if (!isNonAdmin)
                {
                    // Add extra view location formats to all view results (even the partial ones)
                    filterContext.RouteData.DataTokens[ExtraAreaViewLocationsKey] = ExtraAreaViewLocations;

                    // A child action, such as the preview tool on a storefront page, does not make the page an admin page.
                    if (!isChildAction)
                    {
                        httpContext.RequestServices.GetRequiredService<IWorkContext>().IsAdmin = true;
                    }
                }
            }
        }

        public virtual void OnResultExecuted(ResultExecutedContext filterContext)
        {
        }
    }
}
