using System;
using Autofac.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartStore.Core.Infrastructure;
using SmartStore.Web.Framework.Bundling;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Web.Framework
{
    /// <summary>
    /// Makes the SmartStore engine's Autofac container the service provider of the ASP.NET Core host.
    /// The engine populates the host's services into its container and then runs every <c>IDependencyRegistrar</c>,
    /// so it builds the container itself instead of <see cref="AutofacServiceProviderFactory"/>.
    /// </summary>
    public sealed class SmartServiceProviderFactory : IServiceProviderFactory<IServiceCollection>
    {
        public IServiceCollection CreateBuilder(IServiceCollection services) => services;

        public IServiceProvider CreateServiceProvider(IServiceCollection services)
        {
            // LiquidTemplateEngine caches parsed templates in IMemoryCache.
            services.AddMemoryCache();
            // IHttpClientFactory for services and plugins that call external APIs.
            services.AddHttpClient();
            // Localized routes, SEO slugs and the language-keeping link generator.
            services.AddSmartRouting();
            services.AddSmartStoreAssets();

            var engine = EngineContext.Initialize(true, services: services);
            return new AutofacServiceProvider(engine.ContainerManager.Container);
        }
    }

    public static class SmartHostBuilderExtensions
    {
        /// <summary>
        /// Builds the host's services with the SmartStore engine. Call it from Program.cs:
        /// <c>builder.Host.UseSmartStoreEngine();</c>
        /// </summary>
        public static IHostBuilder UseSmartStoreEngine(this IHostBuilder host)
        {
            return host.UseServiceProviderFactory(new SmartServiceProviderFactory());
        }
    }
}
