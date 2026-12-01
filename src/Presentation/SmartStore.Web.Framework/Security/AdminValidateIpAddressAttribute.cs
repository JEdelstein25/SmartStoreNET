using System;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Domain.Security;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Security
{
    /// <summary>
    /// Redirects to the access denied page when <see cref="SecuritySettings.AdminAreaAllowedIpAddresses"/> does not contain the client's address.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
    public class AdminValidateIpAddressAttribute : Attribute, IAuthorizationFilter
    {
        public virtual void OnAuthorization(AuthorizationFilterContext filterContext)
        {
            var httpContext = filterContext?.HttpContext;
            if (httpContext == null)
                return;

            // don't apply filter to child methods
            if (filterContext.IsChildAction())
                return;

            // Prevent lockout
            if (IsLocal(httpContext.Request))
                return;

            var ipAddresses = httpContext.RequestServices.GetRequiredService<SecuritySettings>().AdminAreaAllowedIpAddresses;
            if (ipAddresses == null || ipAddresses.Count == 0)
            {
                // No restrictions
                return;
            }

            var webHelper = httpContext.RequestServices.GetRequiredService<IWebHelper>();
            var curIpAddress = webHelper.GetCurrentIpAddress();
            foreach (var ip in ipAddresses)
            {
                if (ip.Equals(curIpAddress, StringComparison.InvariantCultureIgnoreCase))
                    return;
            }

            // Ensure that it's not the 'Access denied' page
            var accessDeniedUrl = webHelper.GetStoreLocation() + "admin/security/accessdenied";
            if (!webHelper.GetThisPageUrl(false).StartsWith(accessDeniedUrl, StringComparison.InvariantCultureIgnoreCase))
            {
                filterContext.Result = new RedirectResult(accessDeniedUrl);
            }
        }

        /// <summary>
        /// Same check as the classic ASP.NET <c>HttpRequest.IsLocal</c>: the client is on loopback or on the server's own address.
        /// </summary>
        private static bool IsLocal(HttpRequest request)
        {
            var connection = request.HttpContext.Connection;
            var remote = connection.RemoteIpAddress;

            return remote != null && (IPAddress.IsLoopback(remote) || remote.Equals(connection.LocalIpAddress));
        }
    }
}
