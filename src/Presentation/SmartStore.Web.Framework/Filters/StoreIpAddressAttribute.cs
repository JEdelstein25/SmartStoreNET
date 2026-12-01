using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Customers;

namespace SmartStore.Web.Framework.Filters
{
    public class StoreIpAddressAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            if (!DataSettings.DatabaseIsInstalled())
                return;

            if (filterContext?.HttpContext?.Request == null)
                return;

            // Only GET requests.
            if (!HttpMethods.IsGet(filterContext.HttpContext.Request.Method))
                return;

            var services = filterContext.HttpContext.RequestServices;

            if (!services.GetRequiredService<PrivacySettings>().StoreLastIpAddress)
                return;

            // Update IP address.
            var currentIpAddress = services.GetRequiredService<IWebHelper>().GetCurrentIpAddress();

            if (!string.IsNullOrEmpty(currentIpAddress))
            {
                var customer = services.GetRequiredService<IWorkContext>().CurrentCustomer;

                if (customer != null && !customer.Deleted && !customer.IsSystemAccount &&
                    !currentIpAddress.Equals(customer.LastIpAddress, StringComparison.InvariantCultureIgnoreCase))
                {
                    try
                    {
                        customer.LastIpAddress = currentIpAddress;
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
}
