using Autofac;
using Autofac.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Data;
using SmartStore.Data.Setup.Plugins;
using SmartStore.ShippingByWeight.Data;
using SmartStore.ShippingByWeight.Domain;
using SmartStore.ShippingByWeight.Services;

namespace SmartStore.ShippingByWeight
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        private static volatile bool _schemaChecked;

        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            builder.RegisterType<ShippingByWeightService>().As<IShippingByWeightService>().InstancePerLifetimeScope();

            // data layer
            // register named context
            builder.Register(CreateContext)
                .AsSelf()
                .Named<IDbContext>(ShippingByWeightObjectContext.ALIASKEY)
                .InstancePerLifetimeScope();

            // override required repository with our custom context
            builder.RegisterType<EfRepository<ShippingByWeightRecord>>()
                .As<IRepository<ShippingByWeightRecord>>()
                .WithParameter(ResolvedParameter.ForNamed<IDbContext>(ShippingByWeightObjectContext.ALIASKEY))
                .InstancePerLifetimeScope();
        }

        public int Order => 1;

        private static ShippingByWeightObjectContext CreateContext(IComponentContext c)
        {
            var options = PluginObjectContext.CreateOptions<ShippingByWeightObjectContext>(
                c.Resolve<IEfDataProvider>(),
                c.Resolve<DataSettings>().DataConnectionString);

            var context = new ShippingByWeightObjectContext(options);

            // Once per application, where 4.2's MigrateDatabaseInitializer checked the plugin's migrations:
            // refuses a ShippingByWeight schema older than the 4.2 head.
            if (!_schemaChecked)
            {
                PluginDatabase.EnsureAtHead(context);
                _schemaChecked = true;
            }

            return context;
        }
    }
}
