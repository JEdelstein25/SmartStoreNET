using System;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;

namespace SmartStore.Core.Security
{
    /// <summary>
    /// Checks request permission for the current customer.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, Inherited = true, AllowMultiple = true)]
    public partial class PermissionAttribute : Attribute, IAuthorizationFilter
    {
        /// <summary>
        /// e.g. [Permission(PermissionSystemNames.Customer.Read)]
        /// </summary>
        /// <param name="systemName">The system name of the permission.</param>
        /// <param name="showUnauthorizedMessage">Whether to show an unauthorization message.</param>
        public PermissionAttribute(
            string systemName,
            bool showUnauthorizedMessage = true)
        {
            Guard.NotEmpty(systemName, nameof(systemName));

            SystemName = systemName;
            ShowUnauthorizedMessage = showUnauthorizedMessage;
        }

        /// <summary>
        /// The system name of the permission.
        /// </summary>
        public string SystemName { get; private set; }

        /// <summary>
        /// Whether to show an unauthorization message.
        /// </summary>
        public bool ShowUnauthorizedMessage { get; private set; }

        public virtual void OnAuthorization(AuthorizationFilterContext filterContext)
        {
            Guard.NotNull(filterContext, nameof(filterContext));

            // Filter attributes are shared between requests, so the services come from the request scope.
            var services = filterContext.HttpContext.RequestServices;
            var workContext = services.GetRequiredService<IWorkContext>();
            var permissionService = services.GetRequiredService<IPermissionService>();

            if (permissionService.Authorize(SystemName, workContext.CurrentCustomer))
            {
                return;
            }

            try
            {
                HandleUnauthorizedRequest(filterContext, permissionService);
            }
            catch
            {
                filterContext.Result = new StatusCodeResult(StatusCodes.Status401Unauthorized);
            }
        }

        protected virtual void HandleUnauthorizedRequest(AuthorizationFilterContext filterContext, IPermissionService permissionService)
        {
            var httpContext = filterContext.HttpContext;
            var request = httpContext?.Request;

            if (request == null)
            {
                return;
            }

            var message = ShowUnauthorizedMessage
                ? permissionService.GetUnauthorizedMessage(SystemName)
                : string.Empty;

            if (string.Equals(request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.Ordinal))
            {
                if (message.HasValue())
                {
                    httpContext.Response.Headers["X-Message-Type"] = "error";
                    httpContext.Response.Headers["X-Message"] = message;
                }

                if (request.GetTypedHeaders().Accept?.Any(x => x.MediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase)) ?? false)
                {
                    filterContext.Result = AccessDeniedResult(message);
                }
                else
                {
                    var routeValues = filterContext.ActionDescriptor.RouteValues;

                    filterContext.Result = new JsonResult(new
                    {
                        error = true,
                        success = false,
                        controller = routeValues.TryGetValue("controller", out var controller) ? controller : null,
                        action = routeValues.TryGetValue("action", out var action) ? action : null,
                        //message
                    });
                }
            }
            else
            {
                var urlHelper = httpContext.RequestServices.GetRequiredService<IUrlHelperFactory>().GetUrlHelper(filterContext);
                var url = urlHelper.Action("AccessDenied", "Security", new { pageUrl = request.GetEncodedPathAndQuery(), area = "Admin" });

                var tempData = httpContext.RequestServices.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(httpContext);
                tempData["UnauthorizedMessage"] = message;

                filterContext.Result = new RedirectResult(url);
            }
        }

        protected virtual IActionResult AccessDeniedResult(string message)
        {
            var content = message.HasValue() ? $"<div class=\"alert alert-danger\">{message}</div>" : string.Empty;

            return new ContentResult
            {
                Content = content,
                ContentType = "text/html; charset=utf-8"
            };
        }
    }
}
