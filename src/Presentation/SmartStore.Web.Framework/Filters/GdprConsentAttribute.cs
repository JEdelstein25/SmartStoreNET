using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Logging;
using SmartStore.Services;
using SmartStore.Services.Common;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Filters
{
    public class GdprConsentAttribute : Attribute, IActionFilter, IResultFilter
    {
        public void OnActionExecuting(ActionExecutingContext filterContext)
        {
            var services = filterContext.HttpContext.RequestServices;
            if (!services.GetRequiredService<PrivacySettings>().DisplayGdprConsentOnForms)
                return;

            if (filterContext?.ActionDescriptor == null || filterContext?.HttpContext?.Request == null)
                return;

            if (HttpMethods.IsGet(filterContext.HttpContext.Request.Method))
                return;

            var commonServices = services.GetRequiredService<ICommonServices>();
            var customer = commonServices.WorkContext.CurrentCustomer;
            var request = filterContext.HttpContext.Request;
            string hasConsentedToGdpr = request.HasFormContentType ? (string)request.Form["GdprConsent"] : null;

            if (HttpMethods.IsPost(request.Method) && hasConsentedToGdpr.HasValue())
            {
                // set flag which can be accessed in corresponding action
                if (filterContext.Controller is Controller controller)
                {
                    controller.ViewData["GdprConsent"] = hasConsentedToGdpr.Contains("true");
                }

                if (hasConsentedToGdpr.Contains("true"))
                {
                    services.GetRequiredService<IGenericAttributeService>().SaveAttribute(customer, SystemCustomerAttributeNames.HasConsentedToGdpr, true);
                }
                else
                {
                    if (!filterContext.HttpContext.Request.IsAjaxRequest())
                    {
                        // add a validation message
                        filterContext.ModelState.AddModelError("", commonServices.Localization.GetResource("Gdpr.Consent.ValidationMessage"));
                    }
                    else
                    {
                        // notify
                        services.GetRequiredService<INotifier>().Error(commonServices.Localization.GetResource("Gdpr.Consent.ValidationMessage"));
                    }

                    return;
                }
            }
        }

        public void OnActionExecuted(ActionExecutedContext filterContext)
        {
        }

        public void OnResultExecuting(ResultExecutingContext filterContext)
        {
            var services = filterContext.HttpContext.RequestServices;
            if (!services.GetRequiredService<PrivacySettings>().DisplayGdprConsentOnForms)
                return;

            if (filterContext.HttpContext.Items.ContainsKey("GdprConsentRendered"))
                return;

            var result = filterContext.Result;

            // should only run on a full view rendering result or HTML ContentResult
            if (!result.IsHtmlViewResult())
                return;

            var widgetProvider = services.GetRequiredService<IWidgetProvider>();

            if (!filterContext.IsChildAction())
            {
                widgetProvider.RegisterAction(
                    new[] { "gdpr_consent" },
                    "GdprConsent",
                    "Common",
                    new { area = "", isSmall = false });
            }

            widgetProvider.RegisterAction(
                new[] { "gdpr_consent_small" },
                "GdprConsent",
                "Common",
                new { area = "", isSmall = true });

            filterContext.HttpContext.Items["GdprConsentRendered"] = true;
        }

        public void OnResultExecuted(ResultExecutedContext filterContext)
        {
        }
    }
}