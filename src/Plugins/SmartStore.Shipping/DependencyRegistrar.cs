using Autofac;
using Autofac.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Data;
using SmartStore.Data.Setup.Plugins;
using SmartStore.Shipping.Data;
using SmartStore.Shipping.Domain;
using SmartStore.Shipping.Services;

namespace SmartStore.Shipping
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        private static readonly object _headLock = new object();
        private static bool _headChecked;

        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            builder.RegisterType<ShippingByTotalService>().As<IShippingByTotalService>().InstancePerLifetimeScope();

            // Data layer: the plugin's own context, also as a named IDbContext for its repository.
            builder.Register(CreateObjectContext)
                .As<ByTotalObjectContext>()
                .Named<IDbContext>(ByTotalObjectContext.ALIASKEY)
                .InstancePerLifetimeScope();

            builder.RegisterType<EfRepository<ShippingByTotalRecord>>()
                .As<IRepository<ShippingByTotalRecord>>()
                .WithParameter(ResolvedParameter.ForNamed<IDbContext>(ByTotalObjectContext.ALIASKEY))
                .InstancePerLifetimeScope();
        }

        public int Order => 1;

        private static ByTotalObjectContext CreateObjectContext(IComponentContext c)
        {
            var options = PluginObjectContext.CreateOptions<ByTotalObjectContext>(c.Resolve<IEfDataProvider>(), c.Resolve<DataSettings>().DataConnectionString);
            var context = new ByTotalObjectContext(options);

            // The startup check the EF6 MigrateDatabaseInitializer ran on the context's first use: an older 4.x plugin schema throws.
            if (!_headChecked)
            {
                lock (_headLock)
                {
                    if (!_headChecked)
                    {
                        PluginDatabase.EnsureAtHead(context);
                        _headChecked = true;
                    }
                }
            }

            return context;
        }
    }
}
