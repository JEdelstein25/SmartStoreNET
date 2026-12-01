using System;
using System.Linq;
using Microsoft.AspNetCore.Routing;
using SmartStore.Core.Infrastructure;

namespace SmartStore.Web.Framework.Routing
{
    public class RoutePublisher : IRoutePublisher
    {
        private readonly ITypeFinder _typeFinder;

        public RoutePublisher(ITypeFinder typeFinder)
        {
            _typeFinder = typeFinder;
        }

        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            // Conventional routes match and generate in the order they are mapped, as the MVC 5 route table did.
            var routeProviders = _typeFinder.FindClassesOfType<IRouteProvider>(ignoreInactivePlugins: true)
                .Select(x => (IRouteProvider)Activator.CreateInstance(x))
                .OrderByDescending(x => x.Priority)
                .ToList();

            foreach (var provider in routeProviders)
            {
                provider.RegisterRoutes(routes);
            }
        }
    }
}
