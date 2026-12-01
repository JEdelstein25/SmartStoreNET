using System;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Logging;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Filters
{
    /// <summary>
    /// Renders the Error view for an unhandled exception of a <see cref="Controllers.SmartController"/> action
    /// and the NotFound view for a 404 result. In development, exceptions go to the developer exception page instead,
    /// as MVC 5 did with custom errors off.
    /// </summary>
    public class HandleExceptionFilter : IActionFilter, IExceptionFilter
    {
        private readonly ILoggerFactory _loggerFactory;
        private readonly Lazy<IWorkContext> _workContext;
        private readonly IWebHostEnvironment _hostEnvironment;

        public HandleExceptionFilter(ILoggerFactory loggerFactory, Lazy<IWorkContext> workContext, IWebHostEnvironment hostEnvironment)
        {
            _loggerFactory = loggerFactory;
            _workContext = workContext;
            _hostEnvironment = hostEnvironment;
        }

        public virtual void OnActionExecuting(ActionExecutingContext filterContext)
        {
        }

        public virtual void OnActionExecuted(ActionExecutedContext filterContext)
        {
            if (filterContext.IsChildAction())
                return;

            if (filterContext.Result is IStatusCodeActionResult statusCodeResult && statusCodeResult.StatusCode == 404 && !(filterContext.Result is ViewResult))
            {
                // Handle not found (404) from within the MVC pipeline (only called when NotFound() is returned from actions)
                filterContext.Result = Create404Result(filterContext);

                _workContext.Value.IsAdmin = false;
            }
        }

        public void OnException(ExceptionContext filterContext)
        {
            if (filterContext.ExceptionHandled || _hostEnvironment.IsDevelopment())
                return;

            var exception = filterContext.Exception;

            if (!exception.IsFatal())
            {
                LogException(exception, filterContext);
            }

            // A child action's exception goes on to the view that renders it, as in MVC 5.
            if (filterContext.IsChildAction())
                return;

            var controllerName = (string)filterContext.RouteData.Values["controller"];
            var actionName = (string)filterContext.RouteData.Values["action"];

            // if the request is AJAX return JSON data
            if (filterContext.HttpContext.Request.IsAjaxRequest())
            {
                filterContext.Result = new JsonResult(new
                {
                    error = true,
                    controller = controllerName,
                    action = actionName,
                    message = exception.Message
                })
                {
                    StatusCode = StatusCodes.Status500InternalServerError
                };
            }
            else
            {
                filterContext.Result = CreateViewResult(filterContext, "Error", new HandleErrorInfo(exception, controllerName, actionName), StatusCodes.Status500InternalServerError);

                _workContext.Value.IsAdmin = false;
            }

            filterContext.ExceptionHandled = true;
        }

        protected internal static IActionResult Create404Result(ActionContext context)
        {
            var controllerName = (string)context.RouteData.Values["controller"];
            var actionName = (string)context.RouteData.Values["action"];

            return CreateViewResult(
                context,
                "NotFound",
                // Same argument order as MVC 5 (action name in the controller name slot).
                new HandleErrorInfo(new InvalidOperationException("The resource does not exist."), actionName, controllerName),
                (int)HttpStatusCode.NotFound);
        }

        private static ViewResult CreateViewResult(ActionContext context, string viewName, HandleErrorInfo model, int statusCode)
        {
            var services = context.HttpContext.RequestServices;

            return new ViewResult
            {
                ViewName = viewName,
                StatusCode = statusCode,
                ViewData = new ViewDataDictionary<HandleErrorInfo>(services.GetRequiredService<IModelMetadataProvider>(), context.ModelState) { Model = model },
                TempData = services.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(context.HttpContext)
            };
        }

        protected void LogException(Exception exception, ExceptionContext context)
        {
            if (exception == null)
                return;

            if (!DataSettings.DatabaseIsInstalled())
                return;

            try
            {
                var controllerType = (context.ActionDescriptor as Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor)?.ControllerTypeInfo.AsType() ?? typeof(HandleExceptionFilter);
                var logger = _loggerFactory.GetLogger(controllerType);
                logger.Error(exception);
            }
            catch
            {
                // don't throw new exception
            }
        }
    }

}
