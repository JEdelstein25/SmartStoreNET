using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Web.Framework.WebApi.Caching;

namespace SmartStore.WebApi.Infrastructure
{
    /// <summary>
    /// The [EnableQuery] attribute enables clients to modify the query, by using query options such as $expand, $filter, $sort, and $page.
    /// Limits $top and $expand to the merchant's <see cref="SmartStore.Web.Framework.WebApi.WebApiSettings"/>, and pages results
    /// that the client does not page itself with the merchant's MaxTop.
    /// <see href="https://learn.microsoft.com/en-us/odata/webapi-8/fundamentals/query-options"/>
    /// </summary>
    /// <remarks>
    /// [AutoExpand] is ignored when [EnableQuery] is missing. Always required if navigation properties are to be expanded.
    /// </remarks>
    public class WebApiQueryableAttribute : EnableQueryAttribute
    {
        private volatile bool _initialized;

        protected virtual void SetDefaultQueryOptions(HttpContext httpContext)
        {
            if (_initialized || MaxTop != 0)
            {
                return;
            }

            try
            {
                var controllingData = httpContext.RequestServices.GetRequiredService<WebApiCachingControllingData>().Data();

                MaxTop = controllingData.MaxTop;
                MaxExpansionDepth = controllingData.MaxExpansionDepth;

                // Without $top from the client, paging forces the page size specified by the merchant.
                // With $top, it only adds a next link when $top exceeds it, which MaxTop does not allow.
                PageSize = controllingData.MaxTop;

                _initialized = true;
            }
            catch (System.Exception ex)
            {
                ex.Dump();
            }
        }

        public override void OnActionExecuting(ActionExecutingContext actionExecutingContext)
        {
            SetDefaultQueryOptions(actionExecutingContext.HttpContext);

            base.OnActionExecuting(actionExecutingContext);
        }

        public override void OnActionExecuted(ActionExecutedContext actionExecutedContext)
        {
            SetDefaultQueryOptions(actionExecutedContext.HttpContext);

            base.OnActionExecuted(actionExecutedContext);
        }
    }
}
