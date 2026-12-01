using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SmartStore.Web.Framework.Session
{
    public static class SessionServiceCollectionExtensions
    {
        /// <summary>
        /// Registers session state as configured in the former Config/SessionState.config: a 10 minute idle timeout,
        /// stored in <see cref="Microsoft.Extensions.Caching.Distributed.IDistributedCache"/>. The in-memory cache
        /// is only added when no other cache is registered, so a Redis cache can replace it.
        /// The host also calls <c>app.UseSmartSession()</c> before the middleware that reads session state.
        /// </summary>
        public static IServiceCollection AddSmartSession(this IServiceCollection services)
        {
            Guard.NotNull(services, nameof(services));

            services.AddDistributedMemoryCache();
            services.TryAddSingleton(SessionObjectSerializer.Default);
            services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(10);
                options.Cookie.HttpOnly = true;
                // Checkout needs the session; cookie consent must not drop its cookie.
                options.Cookie.IsEssential = true;
            });

            return services;
        }
    }
}
