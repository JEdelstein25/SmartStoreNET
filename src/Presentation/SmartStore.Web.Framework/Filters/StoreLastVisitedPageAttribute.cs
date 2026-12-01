using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Common;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Filters
{
    public class StoreLastVisitedPageAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            if (!DataSettings.DatabaseIsInstalled())
                return;

            if (filterContext?.HttpContext?.Request == null)
                return;

            // Don't apply filter to child methods.
            if (filterContext.IsChildAction())
                return;

            // Only GET requests.
            if (!HttpMethods.IsGet(filterContext.HttpContext.Request.Method))
                return;

            var services = filterContext.HttpContext.RequestServices;

            if (!services.GetRequiredService<CustomerSettings>().StoreLastVisitedPage)
                return;

            var customer = services.GetRequiredService<IWorkContext>().CurrentCustomer;

            if (customer == null || customer.Deleted || customer.IsSystemAccount)
                return;

            var pageUrl = services.GetRequiredService<IWebHelper>().GetThisPageUrl(true);
            var userAgent = services.GetRequiredService<IUserAgent>().RawValue;

            if (pageUrl.HasValue())
            {
                var previousPageUrl = customer.GetAttribute<string>(SystemCustomerAttributeNames.LastVisitedPage);
                if (!pageUrl.IsCaseInsensitiveEqual(previousPageUrl))
                {
                    services.GetRequiredService<IGenericAttributeService>().SaveAttribute(customer, SystemCustomerAttributeNames.LastVisitedPage, pageUrl);
                }
            }

            if (userAgent.HasValue())
            {
                var previousUserAgent = customer.LastUserAgent;
                if (!userAgent.IsCaseInsensitiveEqual(previousUserAgent))
                {
                    try
                    {
                        customer.LastUserAgent = userAgent;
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
