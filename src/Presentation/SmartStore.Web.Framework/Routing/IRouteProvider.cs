using Microsoft.AspNetCore.Routing;

namespace SmartStore.Web.Framework.Routing
{
    /// <summary>
    /// Maps the routes of an assembly (core, admin or plugin) on the host's endpoint route builder.
    /// <see cref="IRoutePublisher"/> calls every provider in descending <see cref="Priority"/>.
    /// </summary>
    public interface IRouteProvider
    {
        void RegisterRoutes(IEndpointRouteBuilder routes);

        int Priority { get; }
    }
}
