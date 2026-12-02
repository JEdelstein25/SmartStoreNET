using Autofac;
using SmartStore.Core.Data;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.DevTools.Filters;
using SmartStore.DevTools.Services;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Filters;
using SmartStore.Web.Framework.UI;

namespace SmartStore.DevTools
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            if (isActiveModule)
            {
                // NOT YET PORTED (#48): the per-request IChronometer (MiniProfilerChronometer while MiniProfiler runs).
                //builder.Register<IChronometer>(c =>
                //{
                //    var ctx = c.Resolve<HttpContextBase>();

                //    if (ProfilerHttpModule.MiniProfilerStarted(ctx.ApplicationInstance))
                //    {
                //        return new MiniProfilerChronometer();
                //    }
                //    return NullChronometer.Instance;
                //}).InstancePerRequest();

                if (DataSettings.DatabaseIsInstalled())
                {
                    // intercept ALL public store controller actions
                    // NOT YET PORTED (#48): builder.RegisterType<ProfilerFilter>().AsActionFilterFor<SmartController>();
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
