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

            // Prevent lockout. A request through a reverse proxy is not local (see HttpExtensions.IsLocal).
            if (httpContext.Request.IsLocal())
                return;

            var ipAddresses = httpContext.RequestServices.GetRequiredService<SecuritySettings>().AdminAreaAllowedIpAddresses;
            if (ipAddresses == null || ipAddresses.Count == 0)
            {
                // No restrictions
                return;
            }

            // The client's address: UseForwardedHeaders sets it from X-Forwarded-For of a trusted proxy. Not IWebHelper.GetCurrentIpAddress,
            // which takes client-supplied headers such as X-Forwarded-For at face value.
            var clientIp = Normalize(httpContext.Connection.RemoteIpAddress);
            foreach (var ip in ipAddresses)
            {
                if (clientIp != null && IPAddress.TryParse(ip?.Trim(), out var allowed) && Normalize(allowed).Equals(clientIp))
                    return;
            }

            var webHelper = httpContext.RequestServices.GetRequiredService<IWebHelper>();

            // Ensure that it's not the 'Access denied' page
            var accessDeniedUrl = webHelper.GetStoreLocation() + "admin/security/accessdenied";
            if (!webHelper.GetThisPageUrl(false).StartsWith(accessDeniedUrl, StringComparison.InvariantCultureIgnoreCase))
            {
                filterContext.Result = new RedirectResult(accessDeniedUrl);
            }
        }

        private static IPAddress Normalize(IPAddress address)
        {
            return address != null && address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        }
    }
}
