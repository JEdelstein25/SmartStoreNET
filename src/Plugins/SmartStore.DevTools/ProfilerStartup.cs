using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Data;
using SmartStore.Services.Authentication;
using SmartStore.Services.Customers;
using StackExchange.Profiling;

namespace SmartStore.DevTools
{
    /// <summary>
    /// MiniProfiler on ASP.NET Core and EF Core. Replaces the MVC 5 ProfilerHttpModule and the startup tasks that registered it
    /// and initialized MiniProfiler.EF6.
    /// </summary>
    public static class ProfilerStartup
    {
        public const string RouteBasePath = "/mini-profiler-resources";

        /// <summary>
        /// Adds the MiniProfiler services, its EF Core diagnostic listener and the startup filter that runs its middleware.
        /// </summary>
        public static void AddProfiler(IServiceCollection services)
        {
            services
                .AddMiniProfiler(o =>
                {
                    o.RouteBasePath = RouteBasePath;
                    o.MaxUnviewedProfiles = 5;
                    o.ShouldProfile = ShouldProfile;
                    // Results, includes and the X-MiniProfiler-Ids header are for admins only (risk #53): no IsLocal fallback,
                    // because behind a local reverse proxy or the orb portal every visitor is on loopback.
                    o.ResultsAuthorize = IsAdmin;
                    // ProfilerFilter adds the action and view steps, as before. MiniProfiler's own filter and view engine wrappers
                    // would replace the theming view engine with a wrapper.
                    o.EnableMvcFilterProfiling = false;
                    o.EnableMvcViewProfiling = false;
                })
                .AddEntityFramework();

            services.AddTransient<IStartupFilter, ProfilerStartupFilter>();
        }

        internal static bool ShouldProfile(HttpRequest request)
        {
            if (!DataSettings.DatabaseIsInstalled())
            {
                return false;
            }

            // The middleware runs ahead of the static files, which the HTTP module never saw.
            var path = request.Path.Value ?? string.Empty;
            if (System.IO.Path.HasExtension(path)
                || path.StartsWith("/admin", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/mini-profiler", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/bundles", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/plugin/", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/taskscheduler", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var settings = request.HttpContext.RequestServices.GetService<ProfilerSettings>();
            if (settings?.EnableMiniProfilerInPublicStore != true)
            {
                return false;
            }

            // Only admins' requests, so that nobody else gets profiled or the X-MiniProfiler-Ids header.
            return IsAdmin(request);
        }

        internal static bool IsAdmin(HttpRequest request)
        {
            var customer = request.HttpContext.RequestServices.GetService<IAuthenticationService>()?.GetAuthenticatedCustomer();
            return customer != null && customer.IsAdmin();
        }

        /// <summary>
        /// Runs the MiniProfiler middleware ahead of the host's pipeline, as the HTTP module ran on every request.
        /// It also serves the profiler's scripts and results under <see cref="RouteBasePath"/>.
        /// </summary>
        private class ProfilerStartupFilter : IStartupFilter
        {
            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
            {
                return app =>
                {
                    app.UseMiniProfiler();
                    next(app);
                };
            }
        }
    }
}
