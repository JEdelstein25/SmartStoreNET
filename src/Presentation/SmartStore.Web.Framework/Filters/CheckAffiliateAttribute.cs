using System;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Services.Affiliates;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Filters
{
    public class CheckAffiliateAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            if (filterContext?.HttpContext?.Request == null)
                return;

            var request = filterContext.HttpContext.Request;
            var services = filterContext.HttpContext.RequestServices;

            if (filterContext.IsChildAction())
                return;

            if (request.Query.TryGetValue("AffiliateId", out var affiliateIdValue))
            {
                var affiliateId = Convert.ToInt32((string)affiliateIdValue);

                if (affiliateId > 0)
                {
                    var affiliate = services.GetRequiredService<IAffiliateService>().GetAffiliateById(affiliateId);
                    if (affiliate != null && !affiliate.Deleted && affiliate.Active)
                    {
                        var customer = services.GetRequiredService<IWorkContext>().CurrentCustomer;
                        if (customer != null && !customer.IsSystemAccount && customer.AffiliateId != affiliate.Id)
                        {
                            customer.AffiliateId = affiliate.Id;
                            services.GetRequiredService<ICustomerService>().UpdateCustomer(customer);
                        }
                    }
                }
            }
        }
    }
}
