using System;
using Microsoft.AspNetCore.Routing;

// use base SmartStore Namespace to ensure the extension methods are always available
namespace SmartStore
{
    public static class RouteExtensions
    {
        public static string GetAreaName(this RouteData routeData)
        {
            // ASP.NET Core keeps the area in the route values, conventional routes may also put it in the data tokens.
            if (routeData.Values.TryGetValue("area", out object area) || routeData.DataTokens.TryGetValue("area", out area))
            {
                return (area as string);
            }

            return null;
        }

        /// <summary>
        /// Generates an identifier for the given route in the form "[{area}.]{controller}.{action}"
        /// </summary>
        public static string GenerateRouteIdentifier(this RouteData routeData)
        {
            string area = routeData.GetAreaName();
            string controller = routeData.GetRequiredString("controller");
            string action = routeData.GetRequiredString("action");

            return "{0}{1}.{2}".FormatInvariant(area.HasValue() ? area + "." : "", controller, action);
        }

        public static bool IsRouteEqual(this RouteData routeData, string controller, string action)
        {
            if (routeData == null)
                return false;

            return routeData.GetRequiredString("controller").IsCaseInsensitiveEqual(controller) && routeData.GetRequiredString("action").IsCaseInsensitiveEqual(action);
        }

        /// <summary>
        /// Gets the route value with the given key as a string.
        /// </summary>
        /// <exception cref="InvalidOperationException">The route value is missing or empty.</exception>
        public static string GetRequiredString(this RouteData routeData, string valueName)
        {
            if (routeData.Values.TryGetValue(valueName, out var value) && value is string str && str.Length > 0)
            {
                return str;
            }

            throw new InvalidOperationException($"The RouteData must contain an item named '{valueName}' with a non-empty string value.");
        }
    }
}
