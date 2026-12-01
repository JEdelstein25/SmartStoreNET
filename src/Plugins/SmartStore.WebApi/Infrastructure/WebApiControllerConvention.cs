using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Results;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using SmartStore.Web.Framework.WebApi;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Infrastructure
{
    /// <summary>
    /// Applies what Web API 2 did for the plugin's API controllers (namespace <see cref="ApiNamespace"/>) and
    /// OData controllers (namespace <see cref="ODataNamespace"/>):
    /// <list type="bullet">
    /// <item>The api/v1 routes: api/{version}/Uploads/{action}/{id} and api/{version}/{controller}/{id}, with the action chosen
    /// by HTTP method as Web API 2 did ([HttpGet] and the like, otherwise the Get/Post/Put/Delete/Patch name prefix, otherwise POST).</item>
    /// <item>HMAC authentication (<see cref="WebApiAuthenticateAttribute"/>) on every action that does not declare it itself.</item>
    /// <item><see cref="HttpResponseExceptionFilter"/>, full error details, and the query filter on actions that return IQueryable.</item>
    /// <item>For API controllers: Newtonsoft.Json (ignoring reference loops, <see cref="WebApiContractResolver"/>) and XML, selectable with $format=json|xml.</item>
    /// </list>
    /// Actions that OData routing does not reach get no route, so the storefront's conventional routes cannot reach them either.
    /// </summary>
    public class WebApiControllerConvention : IApplicationModelConvention
    {
        public const string ApiNamespace = "SmartStore.WebApi.Controllers.Api";
        public const string ODataNamespace = "SmartStore.WebApi.Controllers.OData";

        private static readonly string[] _httpMethods = new[] { "GET", "POST", "PUT", "DELETE", "PATCH", "HEAD", "OPTIONS" };

        public void Apply(ApplicationModel application)
        {
            foreach (var controller in application.Controllers)
            {
                var ns = controller.ControllerType.Namespace;
                var isApi = ns == ApiNamespace;
                var isOData = ns == ODataNamespace;

                if (!isApi && !isOData)
                {
                    continue;
                }

                controller.Filters.Add(new HttpResponseExceptionFilter());
                controller.Filters.Add(new WebApiErrorDetailFilter());

                if (isApi)
                {
                    controller.Filters.Add(new WebApiFormatterFilter());
                }

                var controllerAuthenticates = controller.Attributes.OfType<WebApiAuthenticateAttribute>().Any();

                foreach (var action in controller.Actions)
                {
                    if (!controllerAuthenticates && !action.Attributes.OfType<WebApiAuthenticateAttribute>().Any())
                    {
                        action.Filters.Add(new WebApiAuthenticateAttribute());
                    }

                    if (IsQueryable(action.ActionMethod.ReturnType) && !action.Attributes.OfType<EnableQueryAttribute>().Any())
                    {
                        action.Filters.Add(new WebApiQueryableAttribute());
                    }

                    if (isApi)
                    {
                        AddApiRoute(controller, action);
                    }

                    // Without an attribute route, an action would be reachable through the host's conventional routes.
                    action.Selectors
                        .Where(x => x.AttributeRouteModel == null)
                        .ToList()
                        .Each(x => action.Selectors.Remove(x));
                }
            }
        }

        private static void AddApiRoute(ControllerModel controller, ActionModel action)
        {
            var template = controller.ControllerName.Equals("Uploads", StringComparison.OrdinalIgnoreCase)
                ? "api/{version}/" + controller.ControllerName + "/" + action.ActionName + "/{id?}"
                : "api/{version}/" + controller.ControllerName + "/{id?}";

            foreach (var selector in action.Selectors.Where(x => x.AttributeRouteModel == null))
            {
                selector.AttributeRouteModel = new AttributeRouteModel { Template = template };

                if (!selector.ActionConstraints.OfType<HttpMethodActionConstraint>().Any())
                {
                    var method = _httpMethods.FirstOrDefault(x => action.ActionName.StartsWith(x, StringComparison.OrdinalIgnoreCase)) ?? "POST";
                    selector.ActionConstraints.Add(new HttpMethodActionConstraint(new[] { method }));
                    selector.EndpointMetadata.Add(new HttpMethodMetadata(new[] { method }));
                }
            }
        }

        private static bool IsQueryable(Type type)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(System.Threading.Tasks.Task<>))
            {
                type = type.GetGenericArguments()[0];
            }

            return typeof(System.Linq.IQueryable).IsAssignableFrom(type) || typeof(SingleResult).IsAssignableFrom(type);
        }
    }

    /// <summary>
    /// Full error details for unhandled exceptions, as Web API 2 with IncludeErrorDetailPolicy.Always (HttpError shape).
    /// </summary>
    public class WebApiErrorDetailFilter : IExceptionFilter
    {
        public void OnException(ExceptionContext context)
        {
            if (context.ExceptionHandled)
            {
                return;
            }

            var ex = context.Exception;
            ex.Dump();

            context.Result = new ObjectResult(CreateError(ex)) { StatusCode = StatusCodes.Status500InternalServerError };
            context.ExceptionHandled = true;
        }

        private static Dictionary<string, object> CreateError(Exception ex)
        {
            var error = new Dictionary<string, object>
            {
                ["Message"] = "An error has occurred.",
                ["ExceptionMessage"] = ex.Message,
                ["ExceptionType"] = ex.GetType().FullName,
                ["StackTrace"] = ex.StackTrace
            };

            if (ex.InnerException != null)
            {
                error["InnerException"] = CreateError(ex.InnerException);
            }

            return error;
        }
    }

    /// <summary>
    /// The formatters of Web API 2's api/v1 routes: JSON (Newtonsoft.Json) and XML (XmlSerializer, indented), chosen by the Accept header
    /// or by $format=json|xml.
    /// </summary>
    public class WebApiFormatterFilter : IResultFilter
    {
        private static readonly object _lock = new object();
        private static FormatterCollection<IOutputFormatter> _formatters;

        public void OnResultExecuting(ResultExecutingContext context)
        {
            if (context.Result is not ObjectResult result)
            {
                return;
            }

            result.Formatters = GetFormatters(context.HttpContext);

            var format = context.HttpContext.Request.Query["$format"].ToString();
            if (format.Equals("json", StringComparison.OrdinalIgnoreCase))
            {
                result.ContentTypes = new MediaTypeCollection { "application/json" };
            }
            else if (format.Equals("xml", StringComparison.OrdinalIgnoreCase))
            {
                result.ContentTypes = new MediaTypeCollection { "application/xml" };
            }
        }

        public void OnResultExecuted(ResultExecutedContext context)
        {
        }

        private static FormatterCollection<IOutputFormatter> GetFormatters(HttpContext context)
        {
            if (_formatters == null)
            {
                lock (_lock)
                {
                    if (_formatters == null)
                    {
                        var mvcOptions = context.RequestServices.GetRequiredService<IOptions<MvcOptions>>().Value;
                        var settings = new JsonSerializerSettings
                        {
                            ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                            ContractResolver = new WebApiContractResolver()
                        };

                        _formatters = new FormatterCollection<IOutputFormatter>
                        {
                            new NewtonsoftJsonOutputFormatter(settings, ArrayPool<char>.Shared, mvcOptions, new MvcNewtonsoftJsonOptions()),
                            new XmlSerializerOutputFormatter(new XmlWriterSettings { Indent = true, OmitXmlDeclaration = false, CheckCharacters = false })
                        };
                    }
                }
            }

            return _formatters;
        }
    }
}
