using Autofac;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;

namespace SmartStore.Admin.Infrastructure
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            // #65 registers AdminModelHelper (InstancePerLifetimeScope) when it ports Controllers/AdminModelHelper.cs.

            // Decision #69: no license checks until a real checker replaces this registration.
            builder.RegisterType<Licensing.NullPluginLicenseService>().As<Licensing.IPluginLicenseService>().SingleInstance();

            builder.RegisterType<AdminMvcOptionsSetup>().As<IConfigureOptions<MvcOptions>>().SingleInstance();

            // A global result filter (AdminMvcOptionsSetup) that skips admin controllers.
            builder.RegisterType<PreviewModeFilter>().InstancePerLifetimeScope();
        }

        public int Order => 100;
    }
}
