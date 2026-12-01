using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain;
using SmartStore.Core.Logging;
using SmartStore.Services.Customers;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Filters
{
    public class StoreClosedAttribute : Attribute, IAuthorizationFilter
    {
        private static readonly List<Tuple<string, string>> s_permittedRoutes = new List<Tuple<string, string>>
        {
             new Tuple<string, string>("SmartStore.Web.Controllers.CustomerController", "Login"),
            new Tuple<string, string>("SmartStore.Web.Controllers.CustomerController", "Logout"),
            new Tuple<string, string>("SmartStore.Web.Controllers.HomeController", "StoreClosed"),
            new Tuple<string, string>("SmartStore.Web.Controllers.CommonController", "SetLanguage")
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

            var services = filterContext.HttpContext.RequestServices;
            var storeInformationSettings = services.GetRequiredService<StoreInformationSettings>();
            if (!storeInformationSettings.StoreClosed)
                return;

            if (!IsPermittedRoute(controllerName, actionName))
            {
                if (storeInformationSettings.StoreClosedAllowForAdmins && services.GetRequiredService<IWorkContext>().CurrentCustomer.IsAdmin())
                {
                    //do nothing - allow admin access
                }
                else
                {
                    if (request.IsAjaxRequest())
                    {
                        var localizer = services.GetRequiredService<ILocalizationService>();
                        var storeClosedMessage = "{0} {1}".FormatCurrentUI(
                            localizer.GetResource("StoreClosed", 0, false),
                            localizer.GetResource("StoreClosed.Hint", 0, false));
                        services.GetRequiredService<INotifier>().Error(storeClosedMessage);

                        //filterContext.Result = new ContentResult { Content = "", ContentType = "text/html" };
                    }
                    else
                    {
                        filterContext.Result = new RedirectToRouteResult("StoreClosed", null);
                    }
                }
            }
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
