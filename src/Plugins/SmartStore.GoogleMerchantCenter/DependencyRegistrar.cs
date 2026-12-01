using Autofac;
using Autofac.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Data;
using SmartStore.Data.Setup.Plugins;
using SmartStore.GoogleMerchantCenter.Data;
using SmartStore.GoogleMerchantCenter.Domain;
using SmartStore.GoogleMerchantCenter.Services;

namespace SmartStore.GoogleMerchantCenter
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            builder.RegisterType<GoogleFeedService>().As<IGoogleFeedService>().InstancePerLifetimeScope();

            // One context per scope, for the service and the repository alike.
            builder.Register(c => new GoogleProductObjectContext(PluginObjectContext.CreateOptions<GoogleProductObjectContext>(
                    c.Resolve<IEfDataProvider>(),
                    c.Resolve<DataSettings>().DataConnectionString)))
                .AsSelf()
                .Named<IDbContext>(GoogleProductObjectContext.ALIASKEY)
                .InstancePerLifetimeScope();

            // Override the repository with our own context.
            builder.RegisterType<EfRepository<GoogleProductRecord>>()
                .As<IRepository<GoogleProductRecord>>()
                .WithParameter(ResolvedParameter.ForNamed<IDbContext>(GoogleProductObjectContext.ALIASKEY))
                .InstancePerLifetimeScope();
        }

        public int Order => 1;
    }
}
