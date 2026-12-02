using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Web.Framework.Controllers
{
    /// <summary>
    /// Child actions, which ASP.NET Core does not have: runs a controller action in-process while a view renders and returns
    /// its output as HTML, as MVC 5's <c>Html.Action</c> did. The action goes through the full MVC pipeline (filters, model binding)
    /// with a copy of the parent's <see cref="ActionContext"/>. Its result is not executed against the response:
    /// <see cref="ChildActionMvcOptionsSetup"/> registers a result filter that captures it, and <see cref="InvokeChildActionAsync"/>
    /// renders a <see cref="PartialViewResult"/>, <see cref="ViewResult"/>, <see cref="ViewComponentResult"/> or <see cref="ContentResult"/>.
    /// </summary>
    public static class ChildActionExtensions
    {
        internal const string ParentViewContextKey = "ParentActionViewContext";
        private const string CaptureKey = "SmartStore.ChildActionCapture";

        /// <summary>
        /// Whether the action runs as a child action of a view (MVC 5's <c>ControllerContext.IsChildAction</c>).
        /// </summary>
        public static bool IsChildAction(this ActionContext context)
        {
            return context?.RouteData?.DataTokens.ContainsKey(ParentViewContextKey) == true;
        }

        /// <summary>
        /// The view context that invoked the child action (MVC 5's <c>ControllerContext.ParentActionViewContext</c>), or <c>null</c>.
        /// </summary>
        public static ViewContext GetParentViewContext(this ActionContext context)
        {
            return context?.RouteData?.DataTokens.TryGetValue(ParentViewContextKey, out var value) == true ? value as ViewContext : null;
        }

        /// <summary>
        /// The action context of the request's main action, walking up from child actions.
        /// </summary>
        public static ActionContext GetRootActionContext(this ActionContext context)
        {
            var parent = context.GetParentViewContext();
            return parent == null ? context : parent.GetRootActionContext();
        }

        /// <summary>
        /// Runs <paramref name="actionName"/> of <paramref name="controllerName"/> as a child action of <paramref name="parent"/> and returns its HTML.
        /// Missing <c>area</c> and controller values come from the parent's route, as in MVC 5. Route values that are objects,
        /// such as a model, bind to action parameters of their type.
        /// </summary>
        public static async Task<IHtmlContent> InvokeChildActionAsync(this ViewContext parent, string actionName, string controllerName = null, RouteValueDictionary routeValues = null)
        {
            Guard.NotNull(parent, nameof(parent));
            Guard.NotEmpty(actionName, nameof(actionName));

            var httpContext = parent.HttpContext;
            var services = httpContext.RequestServices;

            // An earlier child action redirected the response (see ChildActionRedirectedException). Code that still renders,
            // such as a caller that caught the exception, gets nothing: the child would run for a page nobody sees.
            if (IsRedirect(httpContext.Response))
            {
                return HtmlString.Empty;
            }

            var values = new RouteValueDictionary(routeValues);
            // MVC 5 told the controller factory where to look with this data token. Controllers are found by area now.
            values.Remove("Namespaces");
            if (!values.ContainsKey("area") && parent.RouteData.Values.TryGetValue("area", out var parentArea))
            {
                values["area"] = parentArea;
            }
            values["controller"] = controllerName.NullEmpty() ?? parent.RouteData.Values["controller"];
            values["action"] = actionName;

            var routeData = new RouteData(values);
            foreach (var router in parent.RouteData.Routers)
            {
                routeData.Routers.Add(router);
            }
            routeData.DataTokens[ParentViewContextKey] = parent;
            var capture = new ChildActionCapture();
            routeData.DataTokens[CaptureKey] = capture;

            var actionDescriptor = SelectAction(httpContext, routeData);

            // The child's own area, controller and action, as the action declares them (no area for an action outside areas),
            // so that links generated inside the child resolve against them. The language SEO code of the request carries over.
            foreach (var pair in actionDescriptor.RouteValues)
            {
                if (pair.Value.HasValue())
                {
                    values[pair.Key] = pair.Value;
                }
                else
                {
                    values.Remove(pair.Key);
                }
            }
            if (!values.ContainsKey(LocalizedRoute.CultureKey) && parent.RouteData.Values.TryGetValue(LocalizedRoute.CultureKey, out var culture))
            {
                values[LocalizedRoute.CultureKey] = culture;
            }

            var actionContext = new ActionContext(httpContext, routeData, actionDescriptor);

            // Link generation does not read the action context's route values: IUrlHelperFactory hands out the URL helper
            // it cached for the request, and LinkGenerator takes ambient values from the request's IRouteValuesFeature.
            // Both point at the child while it runs and renders, and back at the parent afterwards.
            var features = httpContext.Features;
            var previousRouteValuesFeature = features.Get<IRouteValuesFeature>();
            var previousRoutingFeature = features.Get<IRoutingFeature>();
            httpContext.Items.TryGetValue(typeof(IUrlHelper), out var previousUrlHelper);

#pragma warning disable ASPDEPR006 // IActionContextAccessor is obsolete in .NET 10, but plugins and older code may still read it.
            var actionContextAccessor = services.GetService<IActionContextAccessor>();
            var previousActionContext = actionContextAccessor?.ActionContext;
#pragma warning restore ASPDEPR006

            try
            {
                features.Set<IRouteValuesFeature>(new RouteValuesFeature { RouteValues = values });
                features.Set<IRoutingFeature>(new RoutingFeature { RouteData = routeData });
                httpContext.Items.Remove(typeof(IUrlHelper));

                var invoker = services.GetRequiredService<IActionInvokerFactory>().CreateInvoker(actionContext);
                await invoker.InvokeAsync();

                if (!capture.Captured)
                {
                    throw new InvalidOperationException($"The child action '{values["controller"]}.{actionName}' ran, but its result was not captured. Register {nameof(ChildActionMvcOptionsSetup)} as IPostConfigureOptions<MvcOptions>.");
                }

                return await RenderResultAsync(actionContext, capture.Result, parent);
            }
            finally
            {
                features.Set(previousRouteValuesFeature);
                features.Set(previousRoutingFeature);
                if (previousUrlHelper != null)
                {
                    httpContext.Items[typeof(IUrlHelper)] = previousUrlHelper;
                }
                else
                {
                    httpContext.Items.Remove(typeof(IUrlHelper));
                }

                if (actionContextAccessor != null)
                {
                    actionContextAccessor.ActionContext = previousActionContext;
                }
            }
        }

        private static ActionDescriptor SelectAction(Microsoft.AspNetCore.Http.HttpContext httpContext, RouteData routeData)
        {
            var services = httpContext.RequestServices;
            var area = routeData.Values["area"] as string;
            var controller = routeData.Values["controller"] as string;
            var action = (string)routeData.Values["action"];

            var candidates = services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>()
                .Where(x =>
                    RouteValueEquals(x, "action", action) &&
                    RouteValueEquals(x, "controller", controller) &&
                    RouteValueEquals(x, "area", area))
                .ToList<ActionDescriptor>();

            // Applies the action constraints, such as [HttpPost], against the current request, as MVC 5 child actions did.
            var routeContext = new RouteContext(httpContext) { RouteData = routeData };
            var selected = candidates.Count == 0 ? null : services.GetRequiredService<IActionSelector>().SelectBestCandidate(routeContext, candidates);

            return selected ?? throw new InvalidOperationException($"No action '{action}' on controller '{controller}' in area '{area}' can run as a child action of this request.");
        }

        private static bool RouteValueEquals(ActionDescriptor descriptor, string key, string value)
        {
            descriptor.RouteValues.TryGetValue(key, out var actual);
            return string.Equals(actual.NullEmpty(), value.NullEmpty(), StringComparison.OrdinalIgnoreCase);
        }

        private static async Task<IHtmlContent> RenderResultAsync(ActionContext actionContext, IActionResult result, ViewContext parent)
        {
            var services = actionContext.HttpContext.RequestServices;

            switch (result)
            {
                case null:
                case EmptyResult _:
                // Such as a NotFound() of a widget whose entity is gone: nothing to render, and the page keeps its status.
                case StatusCodeResult _:
                    return HtmlString.Empty;
                case ContentResult content:
                    return new HtmlString(content.Content);
                // Redirects the whole response from within the child and ends it, as MVC 5's Response.Redirect did: the exception
                // stops the rest of the page from rendering, and ChildActionRedirectFilter ends the request with the redirect.
                case PermissiveRedirectResult redirect:
                    await redirect.ExecuteResultAsync(actionContext);
                    throw new ChildActionRedirectedException();
                case PartialViewResult partialView:
                    return await RenderViewAsync(actionContext, partialView.ViewName, partialView.ViewEngine, false, partialView.ViewData, partialView.TempData, parent);
                case ViewResult view:
                    return await RenderViewAsync(actionContext, view.ViewName, view.ViewEngine, true, view.ViewData, view.TempData, parent);
                case ViewComponentResult viewComponent:
                    {
                        var viewContext = CreateViewContext(actionContext, NullView.Instance, viewComponent.ViewData, viewComponent.TempData, TextWriter.Null, parent);
                        var helper = services.GetRequiredService<IViewComponentHelper>();
                        ((IViewContextAware)helper).Contextualize(viewContext);
                        return viewComponent.ViewComponentType != null
                            ? await helper.InvokeAsync(viewComponent.ViewComponentType, viewComponent.Arguments)
                            : await helper.InvokeAsync(viewComponent.ViewComponentName, viewComponent.Arguments);
                    }
                default:
                    throw new NotSupportedException($"A child action cannot render a {result.GetType().Name}. Return a partial view, a view component or content.");
            }
        }

        private static async Task<IHtmlContent> RenderViewAsync(
            ActionContext actionContext,
            string viewName,
            IViewEngine viewEngine,
            bool isMainPage,
            ViewDataDictionary viewData,
            ITempDataDictionary tempData,
            ViewContext parent)
        {
            var services = actionContext.HttpContext.RequestServices;
            viewEngine ??= services.GetRequiredService<ICompositeViewEngine>();
            viewName ??= actionContext.ActionDescriptor.RouteValues["action"];

            // As ViewResultExecutor and PartialViewResultExecutor find views.
            var viewResult = viewEngine.GetView(null, viewName, isMainPage);
            if (!viewResult.Success)
            {
                viewResult = viewEngine.FindView(actionContext, viewName, isMainPage);
            }

            viewResult.EnsureSuccessful(Enumerable.Empty<string>());

            var view = viewResult.View;
            using (view as IDisposable)
            using (var writer = new StringWriter())
            {
                var viewContext = CreateViewContext(actionContext, view, viewData, tempData, writer, parent);
                await view.RenderAsync(viewContext);
                return new HtmlString(writer.ToString());
            }
        }

        private static ViewContext CreateViewContext(ActionContext actionContext, IView view, ViewDataDictionary viewData, ITempDataDictionary tempData, TextWriter writer, ViewContext parent)
        {
            var services = actionContext.HttpContext.RequestServices;
            viewData ??= new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), actionContext.ModelState);
            tempData ??= parent.TempData;

            return new ViewContext(actionContext, view, viewData, tempData, writer, services.GetRequiredService<IOptions<MvcViewOptions>>().Value.HtmlHelperOptions);
        }

        internal static bool IsRedirect(Microsoft.AspNetCore.Http.HttpResponse response)
        {
            return response.StatusCode >= 300 && response.StatusCode < 400 && response.Headers.Location.Count > 0;
        }

        internal static ChildActionCapture GetCapture(ActionContext context)
        {
            return context?.RouteData?.DataTokens.TryGetValue(CaptureKey, out var value) == true ? value as ChildActionCapture : null;
        }

        private class NullView : IView
        {
            public static readonly NullView Instance = new NullView();

            public string Path => string.Empty;

            public Task RenderAsync(ViewContext context) => Task.CompletedTask;
        }
    }

    internal class ChildActionCapture
    {
        public bool Captured { get; set; }
        public IActionResult Result { get; set; }
    }

    /// <summary>
    /// Thrown after a child action redirected the response, to stop the page that rendered it.
    /// </summary>
    internal sealed class ChildActionRedirectedException : Exception
    {
        public ChildActionRedirectedException()
            : base("A child action redirected the response.")
        {
        }
    }

    /// <summary>
    /// Ends the request with the redirect of a child action: handles the <see cref="ChildActionRedirectedException"/> that stopped
    /// the page's result, so that the response is the child's redirect without a body. It runs first, around the other result filters.
    /// </summary>
    internal class ChildActionRedirectFilter : IAsyncAlwaysRunResultFilter, IOrderedFilter
    {
        public int Order => int.MinValue;

        public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            var executed = await next();
            if (!executed.ExceptionHandled && executed.Exception is ChildActionRedirectedException && ChildActionExtensions.IsRedirect(context.HttpContext.Response))
            {
                executed.ExceptionHandled = true;
            }
        }
    }

    /// <summary>
    /// Takes the result of a child action and cancels its execution, so that the child does not write to the response.
    /// It runs last, after the other result filters, and also for results of short-circuiting filters (such as authorization).
    /// </summary>
    internal class ChildActionResultFilter : IAlwaysRunResultFilter, IOrderedFilter
    {
        public int Order => int.MaxValue;

        public void OnResultExecuting(ResultExecutingContext context)
        {
            var capture = ChildActionExtensions.GetCapture(context);
            if (capture != null)
            {
                capture.Result = context.Result;
                capture.Captured = true;
                context.Cancel = true;
            }
        }

        public void OnResultExecuted(ResultExecutedContext context)
        {
        }
    }

    /// <summary>
    /// Binds a child action parameter to a route value object of its type, such as a model a widget passes in its route values,
    /// as MVC 5's child action value provider did. Other parameters bind as usual.
    /// </summary>
    internal class ChildActionModelBinderProvider : IModelBinderProvider
    {
        private readonly IList<IModelBinderProvider> _providers;

        public ChildActionModelBinderProvider(IList<IModelBinderProvider> providers)
        {
            _providers = providers;
        }

        public IModelBinder GetBinder(ModelBinderProviderContext context)
        {
            if (context.Metadata.MetadataKind != ModelMetadataKind.Parameter)
            {
                return null;
            }

            IModelBinder inner = null;
            foreach (var provider in _providers)
            {
                if (provider != this && (inner = provider.GetBinder(context)) != null)
                {
                    break;
                }
            }

            return new ChildActionModelBinder(inner);
        }

        private class ChildActionModelBinder : IModelBinder
        {
            private readonly IModelBinder _inner;

            public ChildActionModelBinder(IModelBinder inner)
            {
                _inner = inner;
            }

            public Task BindModelAsync(ModelBindingContext bindingContext)
            {
                if (bindingContext.IsTopLevelObject &&
                    bindingContext.ActionContext.IsChildAction() &&
                    bindingContext.ActionContext.RouteData.Values.TryGetValue(bindingContext.FieldName, out var value) &&
                    value != null &&
                    !(value is string) &&
                    bindingContext.ModelType.IsInstanceOfType(value))
                {
                    bindingContext.Result = ModelBindingResult.Success(value);
                    // The parent view passed an object it already holds, such as a search result with its entities. MVC 5 did not
                    // validate it; validating would walk the entity graph and exceed MvcOptions.MaxValidationDepth.
                    bindingContext.ValidationState[value] = new ValidationStateEntry { SuppressValidation = true };
                    return Task.CompletedTask;
                }

                return _inner?.BindModelAsync(bindingContext) ?? Task.CompletedTask;
            }
        }
    }

    /// <summary>
    /// Adds child action support to MVC: the result filter and the model binder provider. A post-configuration, so that the binder
    /// provider stays first even when other setups insert theirs at the start.
    /// </summary>
    public class ChildActionMvcOptionsSetup : IPostConfigureOptions<MvcOptions>
    {
        public void PostConfigure(string name, MvcOptions options)
        {
            options.Filters.Add(new ChildActionResultFilter());
            options.Filters.Add(new ChildActionRedirectFilter());
            options.ModelBinderProviders.Insert(0, new ChildActionModelBinderProvider(options.ModelBinderProviders));

            for (var i = 0; i < options.Filters.Count; i++)
            {
                if (options.Filters[i] is SaveTempDataAttribute saveTempData)
                {
                    options.Filters[i] = new ParentActionSaveTempDataAttribute(saveTempData);
                }
            }
        }
    }

    /// <summary>
    /// Saves TempData for the request's main action only, as MVC 5 did. ASP.NET Core's TempData filter would save it
    /// when a child action's result is captured and mark it saved for the whole request, so that what the rest of the page read
    /// (such as the layout's notifications) was never removed from the TempData cookie.
    /// </summary>
    internal class ParentActionSaveTempDataAttribute : IFilterFactory, IOrderedFilter
    {
        private readonly SaveTempDataAttribute _inner;

        public ParentActionSaveTempDataAttribute(SaveTempDataAttribute inner)
        {
            _inner = inner;
        }

        public int Order => _inner.Order;

        public bool IsReusable => _inner.IsReusable;

        public IFilterMetadata CreateInstance(IServiceProvider serviceProvider)
        {
            return new Filter(_inner.CreateInstance(serviceProvider));
        }

        private class Filter : IResourceFilter, IResultFilter
        {
            private readonly IResourceFilter _resource;
            private readonly IResultFilter _result;

            public Filter(IFilterMetadata inner)
            {
                _resource = (IResourceFilter)inner;
                _result = (IResultFilter)inner;
            }

            public void OnResourceExecuting(ResourceExecutingContext context)
            {
                if (!context.IsChildAction())
                    _resource.OnResourceExecuting(context);
            }

            public void OnResourceExecuted(ResourceExecutedContext context)
            {
                if (!context.IsChildAction())
                    _resource.OnResourceExecuted(context);
            }

            public void OnResultExecuting(ResultExecutingContext context)
            {
                if (!context.IsChildAction())
                    _result.OnResultExecuting(context);
            }

            public void OnResultExecuted(ResultExecutedContext context)
            {
                if (!context.IsChildAction())
                    _result.OnResultExecuted(context);
            }
        }
    }
}
