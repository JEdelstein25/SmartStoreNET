using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Data;
using SmartStore.Services.Helpers;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Web.Framework.Filters
{
    /// <summary>
    /// Replaces a <see cref="JsonResult"/> with a <see cref="JsonNetResult"/>, which serializes with Json.NET and the shop's time zone.
    /// </summary>
    public class JsonNetAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuted(ActionExecutedContext filterContext)
        {
            if (!DataSettings.DatabaseIsInstalled())
                return;

            if (filterContext?.HttpContext?.Request == null)
                return;

            // Don't apply filter to child methods.
            if (filterContext.IsChildAction())
                return;

            // Handle JsonResult only.
            if (filterContext.Result?.GetType() != typeof(JsonResult))
                return;

            var jsonResult = (JsonResult)filterContext.Result;

            filterContext.Result = new JsonNetResult(filterContext.HttpContext.RequestServices.GetRequiredService<IDateTimeHelper>())
            {
                Data = jsonResult.Value,
                ContentType = jsonResult.ContentType,
                StatusCode = jsonResult.StatusCode
            };
        }
    }

}
