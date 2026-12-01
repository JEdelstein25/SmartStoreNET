using System.Net.Http;
using Autofac;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;

namespace SmartStore.Clickatell
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            // The host does not call AddHttpClient yet. Provide a factory for SendSms,
            // and defer to the host's own as soon as it registers one.
            builder.Register(_ => new ServiceCollection()
                    .AddHttpClient()
                    .BuildServiceProvider()
                    .GetRequiredService<IHttpClientFactory>())
                .As<IHttpClientFactory>()
                .SingleInstance()
                .IfNotRegistered(typeof(IHttpClientFactory));
        }

        public int Order => 1;
    }
}
