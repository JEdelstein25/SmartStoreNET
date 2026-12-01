using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Web.Infrastructure
{
    public partial class GeneralRoutes : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            routes.MapLocalizedRoute(
                "Default_Localized",
                "{controller}/{action}/{id?}",
                new { controller = "Home", action = "Index" },
                new { controller = new IsKnownController() }
            );

            routes.MapControllerRoute(
                "Default",
                "{controller}/{action}/{id?}",
                new { controller = "Home", action = "Index" },
                new { controller = new IsKnownController() }
            );
        }

        public int Priority { get; } = -999;
    }

    internal class IsKnownController : IRouteConstraint
    {
        // The default action of the routes that use this constraint.
        private const string DefaultAction = "Index";

        private readonly static HashSet<string> s_knownControllers = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);

        static IsKnownController()
        {
            var assembly = typeof(IsKnownController).Assembly;
            var controllerTypes = from t in assembly.GetExportedTypes()
                                  where typeof(ControllerBase).IsAssignableFrom(t) && t.Namespace == "SmartStore.Web.Controllers"
                                  select t;

            foreach (var type in controllerTypes)
            {
                var name = type.Name.Substring(0, type.Name.Length - 10);
                s_knownControllers.Add(name);
            }
        }

        public bool Match(HttpContext httpContext, IRouter route, string parameterName, RouteValueDictionary values, RouteDirection routeDirection)
        {
            if (values.TryGetValue(parameterName, out var value))
            {
                var requestedController = Convert.ToString(value);
                if (s_knownControllers.Contains(requestedController))
                {
                    if (requestedController.IsCaseInsensitiveEqual("download"))
                    {
                        // Special case for '~/download'. We have a known controller called "Download", which unfortunately blocks
                        // the usage of the url '~/download' (without action). To be able to use '/download' as a SEO slug,
                        // we check here whether the requested route has an action name other than the default (empty or 'Index').
                        var action = Convert.ToString(values["action"]);
                        if (action.IsEmpty() || string.Equals(action, DefaultAction, StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }
                    }

                    return true;
                }
            }

            return false;
        }
    }
}
