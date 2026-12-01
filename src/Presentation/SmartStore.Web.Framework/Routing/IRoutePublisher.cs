using Microsoft.AspNetCore.Routing;

namespace SmartStore.Web.Framework.Routing
{
    public interface IRoutePublisher
    {
        /// <summary>
        /// Maps the routes of every <see cref="IRouteProvider"/> in active assemblies. Call it from the host's endpoint configuration:
        /// <c>app.Services.GetRequiredService&lt;IRoutePublisher&gt;().RegisterRoutes(app);</c>
        /// </summary>
        void RegisterRoutes(IEndpointRouteBuilder routes);
    }
}
