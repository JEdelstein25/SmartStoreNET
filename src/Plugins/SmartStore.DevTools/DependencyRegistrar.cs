using System.Linq;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Data;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Core.Logging;
using SmartStore.DevTools.Filters;
using SmartStore.DevTools.Services;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Filters;
using SmartStore.Web.Framework.UI;
using StackExchange.Profiling;

namespace SmartStore.DevTools
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            if (isActiveModule)
            {
                // MiniProfiler's services, its EF Core listener and middleware (formerly ProfilerHttpModule and MiniProfilerEF6).
                // The host already has a memory cache; add only what MiniProfiler registers on top of it.
                var services = new ServiceCollection();
                services.AddMemoryCache();
                var hostCount = services.Count;
                ProfilerStartup.AddProfiler(services);
                builder.Populate(services.Skip(hostCount));

                // The middleware started a profiler for this request (MiniProfiler.Current flows with the request).
                builder.Register<IChronometer>(c => MiniProfiler.Current != null ? new MiniProfilerChronometer() : NullChronometer.Instance)
                    .InstancePerLifetimeScope();

                if (DataSettings.DatabaseIsInstalled())
                {
                    // intercept ALL public store controller actions
                    builder.RegisterType<ProfilerFilter>().AsActionFilterFor<SmartController>().InstancePerLifetimeScope();
                    builder.RegisterType<WidgetZoneFilter>().AsActionFilterFor<SmartController>().InstancePerLifetimeScope();
                    builder.RegisterType<MachineNameFilter>().AsResultFilterFor<SmartController>().InstancePerLifetimeScope();

                    // Renders the widget zone overlay in place of each zone's widgets.
                    builder.RegisterDecorator<WidgetZoneSelector, IWidgetSelector>();

                    // Add an action to product detail offer actions
                    //builder.RegisterType<SampleProductDetailActionFilter>()
                    //    .AsActionFilterFor<ProductController>(x => x.ProductDetails(default(int), default(string), null))
                    //    .InstancePerRequest();

                    //// intercept CatalogController's Product action
                    //builder.RegisterType<SampleResultFilter>().AsResultFilterFor<CatalogController>(x => x.Product(default(int), default(string))).InstancePerRequest();
                    //builder.RegisterType<SampleActionFilter>().AsActionFilterFor<PublicControllerBase>().InstancePerRequest();
                    //// intercept CheckoutController's Index action (to hijack the checkout or payment workflow)
                    //builder.RegisterType<SampleCheckoutFilter>().AsActionFilterFor<CheckoutController>(x => x.Index()).InstancePerRequest();
                }

                // Register a custom view template for certain search facets. Register it as InstancePerRequest() if your selector has no Autofac dependencies.
                //builder.RegisterType<CustomFacetTemplateSelector>().As<IFacetTemplateSelector>().InstancePerRequest();
            }
        }

        public int Order => 1;
    }
}
