using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Security;
using SmartStore.Services.Customers;

namespace SmartStore.Web.Framework.WebApi.Security
{
    /// <summary>
    /// Requires an HMAC-signed Web API request (<see cref="WebApiGlobal.AuthenticationScheme"/>) and, when set, the
    /// <see cref="Permission"/>. On success <c>HttpContext.User</c> is the API user's <see cref="SmartStorePrincipal"/>,
    /// which <c>IWorkContext.CurrentCustomer</c> picks up. Otherwise the response is 401 with the HMAC result headers.
    /// </summary>
    /// <example>
    /// <code>
    /// [WebApiAuthenticate(Permission = Permissions.Catalog.Product.Read)]
    /// public class ProductsController : ControllerBase { ... }
    /// </code>
    /// The host calls <c>services.AddSmartStoreWebApiAuthentication()</c>.
    /// </example>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
    public class WebApiAuthenticateAttribute : Attribute, IAsyncAuthorizationFilter
    {
        /// <summary>
        /// The system name of the permission
        /// </summary>
        public string Permission { get; set; }

        public virtual async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var httpContext = context.HttpContext;
            var result = await httpContext.AuthenticateAsync(WebApiGlobal.AuthenticationScheme);

            if (!result.Succeeded)
            {
                context.Result = new ChallengeResult(WebApiGlobal.AuthenticationScheme);
                return;
            }

            // Inform core about the authentication. Note, you cannot use IWorkContext.set_CurrentCustomer here.
            httpContext.User = result.Principal;

            if (!HasPermission(context, result.Principal))
            {
                httpContext.Items[WebApiAuthenticationHandler.ResultItemKey] = HmacResult.UserHasNoPermission;

                var properties = new AuthenticationProperties();
                properties.Items[WebApiAuthenticationHandler.PermissionPropertyKey] = Permission;
                context.Result = new ChallengeResult(WebApiGlobal.AuthenticationScheme, properties);
            }
        }

        protected virtual bool HasPermission(AuthorizationFilterContext context, System.Security.Claims.ClaimsPrincipal principal)
        {
            if (!Permission.HasValue())
            {
                return true;
            }

            try
            {
                var services = context.HttpContext.RequestServices;
                var customerId = ((SmartStoreIdentity)principal.Identity).CustomerId;
                var customer = services.GetRequiredService<ICustomerService>().GetCustomerById(customerId);

                return services.GetRequiredService<IPermissionService>().Authorize(Permission, customer);
            }
            catch (Exception ex)
            {
                // The former attribute allowed the request when the check failed; denying is the safe side.
                ex.Dump();
                return false;
            }
        }
    }
}
