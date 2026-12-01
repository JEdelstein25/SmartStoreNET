using Autofac;
using Autofac.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Data;
using SmartStore.Data.Setup.Plugins;
using SmartStore.Tax.Data;
using SmartStore.Tax.Domain;
using SmartStore.Tax.Services;

namespace SmartStore.Tax
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        private static volatile bool _schemaChecked;

        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            builder.RegisterType<TaxRateService>().As<ITaxRateService>().InstancePerLifetimeScope();

            // One context per scope, for the plugin's install and uninstall as well as for the repository.
            builder.Register(CreateObjectContext)
                .AsSelf()
                .Named<IDbContext>(TaxRateObjectContext.ALIASKEY)
                .InstancePerLifetimeScope();

            // Override the repository with our own context.
            builder.RegisterType<EfRepository<TaxRate>>()
                .As<IRepository<TaxRate>>()
                .WithParameter(ResolvedParameter.ForNamed<IDbContext>(TaxRateObjectContext.ALIASKEY))
                .InstancePerLifetimeScope();
        }

        public int Order => 1;

        private static TaxRateObjectContext CreateObjectContext(IComponentContext c)
        {
            var options = PluginObjectContext.CreateOptions<TaxRateObjectContext>(c.Resolve<IEfDataProvider>(), c.Resolve<DataSettings>().DataConnectionString);
            var context = new TaxRateObjectContext(options);

            // Where EF6's MigrateDatabaseInitializer ran: once per process, with the first use of the context.
            if (!_schemaChecked)
            {
                PluginDatabase.EnsureAtHead(context);
                _schemaChecked = true;
            }

            return context;
        }
    }
}
