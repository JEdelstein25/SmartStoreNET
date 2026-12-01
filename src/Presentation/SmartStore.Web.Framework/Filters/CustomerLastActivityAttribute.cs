using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Filters
{
    public class CustomerLastActivityAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            if (!DataSettings.DatabaseIsInstalled())
                return;

            if (filterContext?.HttpContext?.Request == null)
                return;

            if (filterContext.IsChildAction())
                return;

            if (!HttpMethods.IsGet(filterContext.HttpContext.Request.Method))
                return;

            var services = filterContext.HttpContext.RequestServices;
            var customer = services.GetRequiredService<IWorkContext>().CurrentCustomer;

            // Update last activity date.
            if (customer != null && !customer.Deleted && !customer.IsSystemAccount && customer.LastActivityDateUtc.AddMinutes(1.0) < DateTime.UtcNow)
            {
                try
                {
                    customer.LastActivityDateUtc = DateTime.UtcNow;
                    services.GetRequiredService<ICustomerService>().UpdateCustomer(customer);
                }
                catch (InvalidOperationException ioe)
                {
                    // The exception may occur on the first call after a migration.
                    if (!ioe.IsAlreadyAttachedEntityException())
                    {
                        throw;
                    }
                }
            }
        }
    }
}
