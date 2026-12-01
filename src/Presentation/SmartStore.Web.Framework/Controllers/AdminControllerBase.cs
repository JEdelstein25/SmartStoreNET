using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Web.Framework.Filters;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Framework.Seo;
using SmartStore.Web.Framework.Theming;

namespace SmartStore.Web.Framework.Controllers
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class NonAdminAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuted(ActionExecutedContext filterContext)
        {
            if (!filterContext.IsChildAction())
            {
                filterContext.HttpContext.RequestServices.GetRequiredService<IWorkContext>().IsAdmin = false;
                filterContext.HttpContext.Items["IsNonAdmin"] = true;
            }
        }
    }

    [AdminValidateIpAddress]
    [RewriteUrl(SslRequirement.Yes, Order = 0, AppendTrailingSlash = false, LowercaseUrls = false)]
    [AdminThemed]
    [CustomerLastActivity(Order = int.MaxValue)]
    [StoreIpAddress(Order = int.MaxValue)]
    public abstract class AdminControllerBase : ManageController
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            if (filterContext.IsChildAction())
                return;

            var isNonAdmin = filterContext.Filters.OfType<NonAdminAttribute>().Any();
            Services.WorkContext.IsAdmin = !isNonAdmin;
        }
    }
}
