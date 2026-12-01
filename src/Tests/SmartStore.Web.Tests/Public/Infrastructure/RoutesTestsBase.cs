using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Core.Infrastructure;
using SmartStore.Web.Controllers;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Web.Tests.Public.Infrastructure
{
    /// <summary>
    /// Hosts the storefront's routes on a test server: every <see cref="IRouteProvider"/> of SmartStore.Web, registered by the
    /// host's <see cref="RoutePublisher"/> in the same order. A request only selects its endpoint; the action does not run.
    /// The shop is not installed, so the SEO slug route is not mapped, as in a fresh host.
    /// </summary>
    [TestFixture]
    public abstract class RoutesTestsBase
    {
        private WebApplication _app;
        private TestServer _server;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            DataSettings.Reload();
            Assert.That(DataSettings.DatabaseIsInstalled(), Is.False, "Route tests expect a shop that is not installed.");

            var webAssembly = typeof(HomeController).Assembly;
            var routeProviders = webAssembly.GetTypes()
                .Where(t => typeof(IRouteProvider).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract)
                .ToList();

            var typeFinder = new Mock<ITypeFinder>();
            typeFinder.Setup(x => x.GetAssemblies(It.IsAny<bool>())).Returns(new[] { webAssembly });
            typeFinder
                .Setup(x => x.FindClassesOfType(typeof(IRouteProvider), It.IsAny<IEnumerable<Assembly>>(), It.IsAny<bool>()))
                .Returns(routeProviders);

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddControllers().AddApplicationPart(webAssembly);
            builder.Services.AddSmartRouting();

            _app = builder.Build();
            _app.UseRouting();

            // Stops after endpoint selection: the controllers need none of their services.
            _app.Use((context, next) =>
                context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() != null
                    ? Task.CompletedTask
                    : next(context));

            new RoutePublisher(typeFinder.Object).RegisterRoutes(_app);

            await _app.StartAsync();
            _server = _app.GetTestServer();
        }

        [OneTimeTearDown]
        public async Task TearDown()
        {
            if (_app != null)
            {
                await _app.DisposeAsync();
            }
        }

        /// <summary>
        /// Sends a request for an app relative URL, such as "~/boards/topic/11/?page=2", and returns its context after routing.
        /// </summary>
        protected HttpContext Route(string url, string httpMethod = "GET")
        {
            var path = url.TrimStart('~');
            var query = string.Empty;
            var idx = path.IndexOf('?');
            if (idx > -1)
            {
                query = path.Substring(idx);
                path = path.Substring(0, idx);
            }

            return _server.SendAsync(c =>
            {
                c.Request.Method = httpMethod;
                c.Request.Path = path;
                c.Request.QueryString = new QueryString(query);
            }).GetAwaiter().GetResult();
        }
    }
}
