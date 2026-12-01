using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;

namespace SmartStore.Services.Seo
{
    /// <summary>
    /// An <see cref="IUrlHelper"/> over <see cref="LinkGenerator"/> for code that builds URLs without an MVC action,
    /// such as the XML sitemap, which also runs as a scheduled task.
    /// It works like ASP.NET Core's endpoint routing URL helper on the given <see cref="HttpContext"/>:
    /// paths start with its path base and take ambient route values from its route data.
    /// </summary>
    internal sealed class LinkGeneratorUrlHelper : UrlHelperBase
    {
        private readonly LinkGenerator _linkGenerator;

        public LinkGeneratorUrlHelper(LinkGenerator linkGenerator, HttpContext httpContext)
            : base(new ActionContext(httpContext, httpContext.GetRouteData(), new ActionDescriptor()))
        {
            Guard.NotNull(linkGenerator, nameof(linkGenerator));

            _linkGenerator = linkGenerator;
        }

        /// <summary>
        /// Creates a helper without ambient route values, whose paths start with <paramref name="pathBase"/>.
        /// </summary>
        public static LinkGeneratorUrlHelper WithoutRequest(LinkGenerator linkGenerator, PathString pathBase)
        {
            var httpContext = new DefaultHttpContext();
            httpContext.Request.PathBase = pathBase;

            return new LinkGeneratorUrlHelper(linkGenerator, httpContext);
        }

        public override string Action(UrlActionContext actionContext)
        {
            Guard.NotNull(actionContext, nameof(actionContext));

            var values = GetValuesDictionary(actionContext.Values);

            if (actionContext.Action != null)
            {
                values["action"] = actionContext.Action;
            }
            else if (!values.ContainsKey("action") && AmbientValues.TryGetValue("action", out var action))
            {
                values["action"] = action;
            }

            if (actionContext.Controller != null)
            {
                values["controller"] = actionContext.Controller;
            }
            else if (!values.ContainsKey("controller") && AmbientValues.TryGetValue("controller", out var controller))
            {
                values["controller"] = controller;
            }

            var path = _linkGenerator.GetPathByRouteValues(ActionContext.HttpContext, null, values, fragment: ToFragment(actionContext.Fragment));
            return GenerateUrl(actionContext.Protocol, actionContext.Host, path);
        }

        public override string RouteUrl(UrlRouteContext routeContext)
        {
            Guard.NotNull(routeContext, nameof(routeContext));

            var path = _linkGenerator.GetPathByRouteValues(
                ActionContext.HttpContext,
                routeContext.RouteName,
                routeContext.Values,
                fragment: ToFragment(routeContext.Fragment));

            return GenerateUrl(routeContext.Protocol, routeContext.Host, path);
        }

        private static FragmentString ToFragment(string fragment)
        {
            return fragment == null ? FragmentString.Empty : new FragmentString("#" + fragment);
        }
    }
}
