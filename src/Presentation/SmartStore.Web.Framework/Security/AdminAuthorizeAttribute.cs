using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Security;

namespace SmartStore.Web.Framework.Security
{
    /// <summary>
    /// Requires the backend access permission. Without it the request is challenged, which the cookie
    /// authentication scheme turns into a redirect to the login page (as Forms authentication did for a 401).
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, Inherited = true, AllowMultiple = true)]
    public class AdminAuthorizeAttribute : Attribute, IAuthorizationFilter
    {
        private static bool IsAdminPageRequested(AuthorizationFilterContext filterContext)
        {
            if (filterContext.ActionDescriptor is ControllerActionDescriptor descriptor)
            {
                return descriptor.MethodInfo.IsDefined(typeof(AdminAuthorizeAttribute), true)
                    || descriptor.ControllerTypeInfo.IsDefined(typeof(AdminAuthorizeAttribute), true);
            }

            return filterContext.ActionDescriptor.EndpointMetadata.OfType<AdminAuthorizeAttribute>().Any();
        }

        public void OnAuthorization(AuthorizationFilterContext filterContext)
        {
            Guard.NotNull(filterContext, nameof(filterContext));

            if (IsAdminPageRequested(filterContext) && !HasAdminAccess(filterContext))
            {
                filterContext.Result = new ChallengeResult();
            }
        }

        public virtual bool HasAdminAccess(AuthorizationFilterContext filterContext)
        {
            var permissionService = filterContext.HttpContext.RequestServices.GetRequiredService<IPermissionService>();

            return permissionService.Authorize(Permissions.System.AccessBackend)
                || permissionService.AuthorizeByAlias(Permissions.System.AccessBackend);
        }
    }
}
