using System;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace SmartStore.Web.Framework.WebApi
{
    /// <summary>
    /// Ends an API action with the given status code and body, as Web API 2's HttpResponseException did.
    /// Needs <see cref="HttpResponseExceptionFilter"/> on the controller or in <c>MvcOptions.Filters</c>.
    /// </summary>
    public class HttpResponseException : Exception
    {
        public HttpResponseException(HttpStatusCode statusCode, object value = null)
            : base("HTTP " + (int)statusCode)
        {
            StatusCode = statusCode;
            Value = value;
        }

        public HttpStatusCode StatusCode { get; }

        public object Value { get; }
    }

    /// <summary>
    /// Turns an <see cref="HttpResponseException"/> thrown by an action into its response.
    /// </summary>
    public class HttpResponseExceptionFilter : IActionFilter, IOrderedFilter
    {
        // Runs after the other action filters, so they see the response.
        public int Order => int.MaxValue - 10;

        public void OnActionExecuting(ActionExecutingContext context)
        {
        }

        public void OnActionExecuted(ActionExecutedContext context)
        {
            if (context.Exception is HttpResponseException ex)
            {
                context.Result = new ObjectResult(ex.Value) { StatusCode = (int)ex.StatusCode };
                context.ExceptionHandled = true;
            }
        }
    }
}
