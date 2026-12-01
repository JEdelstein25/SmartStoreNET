using System;
using Autofac;

namespace SmartStore.Rules
{
    public class RuleModule : Autofac.Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<RuleStorage>().As<IRuleStorage>().InstancePerLifetimeScope();
            builder.RegisterType<RuleFactory>().As<IRuleFactory>().InstancePerLifetimeScope();

            // Rendering.
            builder.RegisterType<RuleTemplateSelector>().As<IRuleTemplateSelector>().InstancePerLifetimeScope();

            // Register provider resolver delegate.
            builder.Register<Func<RuleScope, IRuleProvider>>(c =>
            {
                // TODO: register providers explicitly
                var cc = c.Resolve<IComponentContext>();
                return key => cc.ResolveKeyed<IRuleProvider>(key);
            });
        }
    }
}
