using System.Linq;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.FacebookAuth.Core;

namespace SmartStore.FacebookAuth
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            // The host already added the authentication core services. Add only what the Facebook scheme registers on top of them.
            var services = new ServiceCollection();
            services.AddAuthentication();
            var coreCount = services.Count;

            FacebookAuthentication.AddServices(services);
            builder.Populate(services.Skip(coreCount));
        }

        public int Order => 1;
    }
}
