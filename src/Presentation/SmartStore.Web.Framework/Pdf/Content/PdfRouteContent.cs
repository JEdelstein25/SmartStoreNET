using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Services.Pdf;

namespace SmartStore.Web.Framework.Pdf
{
    /// <summary>
    /// The absolute URL of a route or action, which the PDF converter loads.
    /// </summary>
    public class PdfRouteContent : PdfUrlContent
    {
        public PdfRouteContent(string routeName, ActionContext actionContext)
            : this(routeName, null, null, null, actionContext)
        {
        }

        public PdfRouteContent(string routeName, RouteValueDictionary routeValues, ActionContext actionContext)
            : this(routeName, null, null, routeValues, actionContext)
        {
        }

        public PdfRouteContent(string action, string controller, ActionContext actionContext)
            : this(null, action, controller, null, actionContext)
        {
        }

        public PdfRouteContent(string action, string controller, RouteValueDictionary routeValues, ActionContext actionContext)
            : this(null, action, controller, routeValues, actionContext)
        {
        }

        protected PdfRouteContent(string routeName, string action, string controller, RouteValueDictionary routeValues, ActionContext actionContext)
            : base(GenerateUrl(routeName, action, controller, routeValues, actionContext))
        {
        }

        private static string GenerateUrl(string routeName, string action, string controller, RouteValueDictionary routeValues, ActionContext actionContext)
        {
            Guard.NotNull(actionContext, nameof(actionContext));

            var urlHelper = actionContext.HttpContext.RequestServices.GetRequiredService<IUrlHelperFactory>().GetUrlHelper(actionContext);
            var scheme = actionContext.HttpContext.Request.Scheme;

            return routeName != null
                ? urlHelper.RouteUrl(routeName, routeValues, scheme)
                : urlHelper.Action(action, controller, routeValues, scheme);
        }
    }
}
