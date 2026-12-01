using Autofac;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Services.Search.Rendering;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Infrastructure
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            // NOT YET PORTED: CatalogHelper and OrderHelper (Controllers) and the installation localization service and
            // seed data (Infrastructure/Installation) register here again when their tasks port them (#72 to #76).

            builder.RegisterType<DefaultWidgetSelector>().As<IWidgetSelector>().InstancePerLifetimeScope();
            builder.RegisterType<DefaultFacetTemplateSelector>().As<IFacetTemplateSelector>().SingleInstance();
        }

        public int Order => 2;
    }
}
