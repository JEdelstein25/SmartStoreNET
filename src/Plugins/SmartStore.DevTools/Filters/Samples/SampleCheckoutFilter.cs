using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartStore.Core.Logging;

namespace SmartStore.DevTools.Filters
{
    /// <summary>
    /// Hijacks the checkout: redirects to <see cref="Controllers.MyCheckoutController"/>.
    /// Uncomment the route "SmartStore.DevTools.MyCheckout" in <see cref="RouteProvider"/> when you register this filter.
    /// </summary>
    public class SampleCheckoutFilter : IActionFilter
    {
        private readonly INotifier _notifier;

        public SampleCheckoutFilter(INotifier notifier)
        {
            _notifier = notifier;
        }

        public void OnActionExecuting(ActionExecutingContext filterContext)
        {
        }

        public void OnActionExecuted(ActionExecutedContext filterContext)
        {
            // The route's area and controller must be in the values: link generation does not take them from the route name.
            var routeValues = new { area = "SmartStore.DevTools", controller = "MyCheckout", action = "MyBillingAddress" };
            filterContext.Result = new RedirectToRouteResult("SmartStore.DevTools.MyCheckout", routeValues);
        }
    }
}
