using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartStore.Core.Logging;

namespace SmartStore.DevTools.Filters
{
    public class SampleActionFilter : IActionFilter
    {
        private readonly INotifier _notifier;

        public SampleActionFilter(INotifier notifier)
        {
            _notifier = notifier;
        }

        public void OnActionExecuting(ActionExecutingContext filterContext)
        {
            var descriptor = (ControllerActionDescriptor)filterContext.ActionDescriptor;
            Debug.WriteLine("Executing: {0} - {1}".FormatInvariant(descriptor.ControllerName, descriptor.ActionName));
            _notifier.Information("Yeah, my plugin action filter works. NICE!");
            // Do something meaningful here ;-)
        }

        public void OnActionExecuted(ActionExecutedContext filterContext)
        {
            var descriptor = (ControllerActionDescriptor)filterContext.ActionDescriptor;
            Debug.WriteLine("Executed: {0} - {1}".FormatInvariant(descriptor.ControllerName, descriptor.ActionName));
        }
    }
}
