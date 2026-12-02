using System;
using System.Collections.Generic;
using System.Net.Http;
using Autofac;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Localization;
using SmartStore.Services;
using SmartStore.Services.Authentication;
using SmartStore.Services.Catalog.Extensions;
using SmartStore.Services.Catalog.Modelling;
using SmartStore.Services.Search.Extensions;
using SmartStore.Templating;
using SmartStore.Templating.Liquid;
using SmartStore.Utilities;
using SmartStore.Web.Framework.WebApi.Caching;

namespace SmartStore.Web.Framework.Tests
{
    [TestFixture]
    public class DependencyRegistrarTests
    {
        private WebApplication _app;

        [OneTimeSetUp]
        public void SetUp()
        {
            var builder = WebApplication.CreateBuilder();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string> { ["sm:EnableDynamicDiscovery"] = "false" });
            builder.Services.AddRouting();
            builder.Host.UseSmartStoreEngine();
            _app = builder.Build();

            // A shop's Settings.txt; the context must be created from it without opening a connection.
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            _app?.DisposeAsync().AsTask().Wait();
            DataSettings.Reload();
        }

        [Test]
        public void Resolves_request_services_once_per_request_scope()
        {
            object First(IServiceScope scope, System.Type type)
            {
                // Request services read the request through IHttpContextAccessor, as during a request.
                scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
                    new DefaultHttpContext { RequestServices = scope.ServiceProvider };
                return scope.ServiceProvider.GetRequiredService(type);
            }

            var types = new[]
            {
                typeof(IWorkContext), typeof(IStoreContext), typeof(IDbContext), typeof(IRequestCache), typeof(IWebHelper),
                typeof(ILocalizationFileResolver), typeof(IAuthenticationService), typeof(IProductVariantQueryFactory)
            };

            using var scope1 = _app.Services.CreateScope();
            using var scope2 = _app.Services.CreateScope();

            foreach (var type in types)
            {
                var a = First(scope1, type);
                Assert.That(a, Is.Not.Null, type.Name);
                Assert.That(scope1.ServiceProvider.GetRequiredService(type), Is.SameAs(a), type.Name + " within one request");
                Assert.That(First(scope2, type), Is.Not.SameAs(a), type.Name + " across requests");
            }

            // Application-wide: one engine for every request.
            Assert.That(scope1.ServiceProvider.GetRequiredService<ITemplateEngine>(),
                Is.InstanceOf<LiquidTemplateEngine>().And.SameAs(scope2.ServiceProvider.GetRequiredService<ITemplateEngine>()));
        }

        [Test]
        public void Resolves_one_WebApi_cache_for_every_request()
        {
            using var scope1 = _app.Services.CreateScope();
            using var scope2 = _app.Services.CreateScope();

            Assert.That(scope1.ServiceProvider.GetRequiredService<WebApiCachingUserData>(),
                Is.SameAs(scope2.ServiceProvider.GetRequiredService<WebApiCachingUserData>()));
            Assert.That(scope1.ServiceProvider.GetRequiredService<WebApiCachingControllingData>(),
                Is.SameAs(scope2.ServiceProvider.GetRequiredService<WebApiCachingControllingData>()));
        }

        [Test]
        public void Resolves_http_client_factory()
        {
            using var scope = _app.Services.CreateScope();

            var factory = scope.ServiceProvider.GetRequiredService<IHttpClientFactory>();

            Assert.That(factory, Is.SameAs(_app.Services.GetRequiredService<IHttpClientFactory>()));
            using var client = factory.CreateClient();
            Assert.That(client, Is.Not.Null);
        }

        [Test]
        public void Resolves_file_download_manager_without_a_request()
        {
            // The importers and CreateAttachmentsConsumer take it, and imports run as background tasks without an HttpContext.
            using var scope = _app.Services.CreateScope();
            Assert.That(scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext, Is.Null);

            var lazy = scope.ServiceProvider.GetRequiredService<ILifetimeScope>().Resolve<Lazy<FileDownloadManager>>();

            Assert.That(lazy.Value, Is.Not.Null);
        }

        [Test]
        public void Resolves_url_helpers_in_a_request_scope()
        {
            // Both read the working language when they are created, which needs the database; a fixed work context stands in.
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingLanguage).Returns(new Language { Id = 1 });

            using var request = _app.Services.CreateScope();
            request.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
                new DefaultHttpContext { RequestServices = request.ServiceProvider };
            using var scope = request.ServiceProvider.GetRequiredService<ILifetimeScope>()
                .BeginLifetimeScope(b => b.RegisterInstance(workContext.Object));

            var productUrlHelper = scope.Resolve<ProductUrlHelper>();
            var facetUrlHelper = scope.Resolve<FacetUrlHelper>();

            Assert.That(scope.Resolve<ProductUrlHelper>(), Is.SameAs(productUrlHelper));
            Assert.That(scope.Resolve<FacetUrlHelper>(), Is.SameAs(facetUrlHelper));
        }
    }

    [TestFixture]
    public class CoreModuleTests
    {
        // Declares its own property, so each closed type has a different PropertyInfo.
        public class Probe<T>
        {
            public ICommonServices Services { get; set; }
        }

        [SetUp]
        public void SetUp()
        {
            // CoreModule injects ICommonServices only into an installed shop; Reload clears the cached answer.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";
        }

        [TearDown]
        public void TearDown()
        {
            DataSettings.Reload();
        }

        [Test]
        public void Injects_common_services_into_each_closed_generic()
        {
            var services = new Mock<ICommonServices>().Object;
            var builder = new ContainerBuilder();
            builder.RegisterModule(new CoreModule(new Mock<ITypeFinder>().Object));
            builder.RegisterInstance(services).As<ICommonServices>();
            builder.RegisterGeneric(typeof(Probe<>));
            using var container = builder.Build();

            // Autofac shares one metadata dictionary across the closed registrations of an open generic.
            container.Resolve<Probe<int>>();
            var second = container.Resolve<Probe<string>>();
            // Resolve the first closing again after the second one was registered.
            var first = container.Resolve<Probe<int>>();

            Assert.That(first.Services, Is.SameAs(services));
            Assert.That(second.Services, Is.SameAs(services));
        }
    }
}
