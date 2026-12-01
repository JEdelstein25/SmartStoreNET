using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.OData.Routing.Conventions;
using Microsoft.OData.ModelBuilder;
using SmartStore.Core.Infrastructure;

namespace SmartStore.WebApi.Infrastructure
{
    /// <summary>
    /// Adds entity sets, actions, functions and routing conventions to the Web API's OData model.
    /// Every implementation in an active plugin is created and called once, when the OData options are built.
    /// </summary>
    public interface IWebApiConfigurationProvider
    {
        void Configure(WebApiConfigurationBroadcaster configData);

        int Priority { get; }
    }

    public interface IWebApiConfigurationPublisher
    {
        void Configure(WebApiConfigurationBroadcaster data);
    }

    public class WebApiConfigurationBroadcaster
    {
        /// <summary>
        /// The root service provider.
        /// </summary>
        public IServiceProvider Services { get; set; }

        public ODataConventionModelBuilder ModelBuilder { get; set; }

        /// <summary>
        /// The OData routing conventions of the odata/v1 route. They apply in the order of <see cref="IODataControllerActionConvention.Order"/>.
        /// </summary>
        public IList<IODataControllerActionConvention> RoutingConventions { get; set; }
    }

    public class WebApiConfigurationPublisher : IWebApiConfigurationPublisher
    {
        private readonly ITypeFinder _typeFinder;

        public WebApiConfigurationPublisher(ITypeFinder typeFinder)
        {
            _typeFinder = typeFinder;
        }

        public void Configure(WebApiConfigurationBroadcaster configData)
        {
            var providers = _typeFinder.FindClassesOfType<IWebApiConfigurationProvider>(ignoreInactivePlugins: true)
                .Select(x => (IWebApiConfigurationProvider)Activator.CreateInstance(x))
                .OrderByDescending(x => x.Priority)
                .ToList();

            providers.Each(x => x.Configure(configData));
        }
    }
}
