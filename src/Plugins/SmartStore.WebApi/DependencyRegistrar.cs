using System.Linq;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.OData.Routing.Controllers;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.WebApi.Infrastructure;
using SmartStore.WebApi.Services;

namespace SmartStore.WebApi
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            builder.RegisterType<WebApiPluginService>().As<IWebApiPluginService>().InstancePerLifetimeScope();
            builder.RegisterType<WebApiPdfHelper>().InstancePerLifetimeScope();
            builder.RegisterType<WebApiConfigurationPublisher>().As<IWebApiConfigurationPublisher>().SingleInstance();

            // The host activates controllers from the container and registers only those of the store's assemblies,
            // so OData's own controller ($metadata and the service document) needs registering here.
            builder.RegisterType<MetadataController>().InstancePerDependency();

            // The host already added the MVC core services. Add only what OData, CORS and the Web API conventions register on top of them.
            var services = new ServiceCollection();
            services.AddMvcCore();
            var coreCount = services.Count;

            WebApiStartup.AddWebApi(services);
            builder.Populate(services.Skip(coreCount));
        }

        public int Order => 1;
    }
}
