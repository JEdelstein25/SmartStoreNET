using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Data;
using SmartStore.Core.Security;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Filters
{
    public class PublicStoreAllowNavigationAttribute : Attribute, IAuthorizationFilter
    {
        private static readonly List<Tuple<string, string>> s_permittedRoutes = new List<Tuple<string, string>>
        {
             new Tuple<string, string>("SmartStore.Web.Controllers.CustomerController", "Login"),
            new Tuple<string, string>("SmartStore.Web.Controllers.CustomerController", "Logout"),
            new Tuple<string, string>("SmartStore.Web.Controllers.CustomerController", "Register"),
            new Tuple<string, string>("SmartStore.Web.Controllers.CustomerController", "PasswordRecovery"),
            new Tuple<string, string>("SmartStore.Web.Controllers.CustomerController", "PasswordRecoveryConfirm"),
            new Tuple<string, string>("SmartStore.Web.Controllers.CustomerController", "AccountActivation"),
            new Tuple<string, string>("SmartStore.Web.Controllers.CustomerController", "CheckUsernameAvailability"),
            new Tuple<string, string>("SmartStore.Web.Controllers.MenuController", "OffCanvas"),
            new Tuple<string, string>("SmartStore.Web.Controllers.ShoppingCartController", "CartSummary")
        };

        public virtual void OnAuthorization(AuthorizationFilterContext filterContext)
        {
            if (filterContext == null || filterContext.HttpContext == null)
                return;

            var request = filterContext.HttpContext.Request;
            if (request == null)
                return;

            // Don't apply filter to child methods.
            if (filterContext.IsChildAction())
                return;

            var actionDescriptor = filterContext.ActionDescriptor as ControllerActionDescriptor;
            string actionName = actionDescriptor?.ActionName;
            if (String.IsNullOrEmpty(actionName))
                return;

            // The full type name, as MVC 5's Controller.ToString().
            string controllerName = actionDescriptor.ControllerTypeInfo.FullName;
            if (String.IsNullOrEmpty(controllerName))
                return;

            if (!DataSettings.DatabaseIsInstalled())
                return;

            if (!HasStoreAccess(filterContext.HttpContext.RequestServices.GetRequiredService<IPermissionService>()) && !IsPermittedRoute(controllerName, actionName))
            {
                filterContext.Result = new UnauthorizedResult();
            }
        }

        protected virtual bool HasStoreAccess(IPermissionService permissionService)
        {
            if (permissionService.Authorize(Permissions.System.AccessShop))
            {
                return true;
            }

            if (permissionService.AuthorizeByAlias(Permissions.System.AccessShop))
            {
                return true;
            }

            return false;
        }

        private static bool IsPermittedRoute(string controllerName, string actionName)
        {
            foreach (var route in s_permittedRoutes)
            {
                if (controllerName.IsCaseInsensitiveEqual(route.Item1) && actionName.IsCaseInsensitiveEqual(route.Item2))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
