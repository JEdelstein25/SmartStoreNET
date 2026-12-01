using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace SmartStore.Core.Infrastructure.DependencyManagement
{
    /// <summary>
    /// Disposes every disposable object in <see cref="HttpContext.Items"/> when the request ends.
    /// The request's Autofac lifetime scope is created and disposed by ASP.NET Core
    /// (Autofac.Extensions.DependencyInjection), so this middleware only cleans up the items.
    /// </summary>
    public class RequestLifetimeMiddleware
    {
        private readonly RequestDelegate _next;

        public RequestLifetimeMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            finally
            {
                PurgeContextItems(context);
            }
        }

        private static void PurgeContextItems(HttpContext context)
        {
            var items = context.Items;
            if (items.Count == 0)
            {
                return;
            }

            foreach (var obj in items.Values.OfType<IDisposable>().ToArray())
            {
                try
                {
                    obj.Dispose();
                }
                catch { }
            }
        }
    }
}
