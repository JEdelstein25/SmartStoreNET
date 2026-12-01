using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Autofac;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Admin.Infrastructure.Licensing;
using SmartStore.Core;
using SmartStore.Core.Configuration;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Core.Localization;
using SmartStore.Core.Plugins;
using SmartStore.Core.Security;
using SmartStore.Services;
using SmartStore.Services.Configuration;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Plugins;
using SmartStore.Web.Framework.Theming;

namespace SmartStore.Admin.Tests.Controllers
{
    /// <summary>
    /// A plugin whose settings form posts to the Plugins configure page itself (Html.BeginForm() without arguments),
    /// as the Shipping and ShippingByWeight plugins do.
    /// </summary>
    public class FakeConfigurablePlugin : BasePlugin, IConfigurable
    {
        public void GetConfigurationRoute(out string actionName, out string controllerName, out RouteValueDictionary routeValues)
        {
            actionName = "Configure";
            controllerName = "FakeConfig";
            routeValues = new RouteValueDictionary { { "area", "FakePlugin" } };
        }
    }

    /// <summary>A provider whose settings form posts to the provider configure page, as payment and shipping providers do.</summary>
    public class FakeConfigurableProvider : IProvider, IConfigurable
    {
        public void GetConfigurationRoute(out string actionName, out string controllerName, out RouteValueDictionary routeValues)
        {
            actionName = "Configure";
            controllerName = "FakeConfig";
            routeValues = new RouteValueDictionary { { "area", "FakePlugin" } };
        }
    }

    [Area("FakePlugin")]
    public class FakeConfigController : Controller
    {
        public static List<string> Calls { get; } = new List<string>();

        public IActionResult Configure() => Content("<p id=\"fake-get\">settings form</p>");

        [HttpPost]
        public IActionResult Configure(string rate, string currency)
        {
            Calls.Add(rate + "|" + currency);
            return Content("<p id=\"fake-post\">saved " + WebUtility.HtmlEncode(rate) + " " + WebUtility.HtmlEncode(currency) + "</p>");
        }
    }

    [TestFixture]
    public class PluginConfigurePostTests
    {
        private IEngine _previousEngine;
        private WebApplication _app;
        private HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            var descriptor = new PluginDescriptor
            {
                SystemName = "SmartStore.FakePlugin",
                FriendlyName = "Fake plugin",
                Installed = true,
                IsConfigurable = true,
                PluginClrType = typeof(FakeConfigurablePlugin),
                PhysicalPath = System.IO.Path.GetTempPath()
            };

            // PluginDescriptor.Instance() resolves the plugin from the engine's container; ToModel() needs the type finder.
            var containerBuilder = new ContainerBuilder();
            containerBuilder.RegisterType<FakeConfigurablePlugin>();
            var containerManager = new ContainerManager(containerBuilder.Build());
            _previousEngine = Singleton<IEngine>.Instance;
            var engine = new Mock<IEngine>();
            engine.Setup(x => x.Resolve<ITypeFinder>(It.IsAny<string>())).Returns(NullTypeFinder.Instance);
            engine.SetupGet(x => x.ContainerManager).Returns(containerManager);
            EngineContext.Replace(engine.Object);

            var providerManager = new Mock<IProviderManager>();
            providerManager.Setup(x => x.GetProvider("SmartStore.FakeProvider", It.IsAny<int>())).Returns(new Provider<IProvider>(
                new Lazy<IProvider, ProviderMetadata>(
                    () => new FakeConfigurableProvider(),
                    new ProviderMetadata { SystemName = "SmartStore.FakeProvider", FriendlyName = "Fake provider", ResourceKeyPattern = "Providers.{1}.{0}", IsConfigurable = true })));

            var pluginFinder = new Mock<IPluginFinder>();
            pluginFinder.Setup(x => x.GetPluginDescriptorBySystemName(descriptor.SystemName, It.IsAny<bool>())).Returns(descriptor);

            var language = new Language { Id = 1, LanguageCulture = "en-US", UniqueSeoCode = "en" };
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingLanguage).Returns(language);
            var permissions = new Mock<IPermissionService>();
            permissions.Setup(x => x.Authorize(It.IsAny<string>())).Returns(true);
            permissions.Setup(x => x.Authorize(It.IsAny<string>(), It.IsAny<Core.Domain.Customers.Customer>())).Returns(true);
            var commonServices = new Mock<ICommonServices>();
            commonServices.SetupGet(x => x.WorkContext).Returns(workContext.Object);
            commonServices.SetupGet(x => x.Permissions).Returns(permissions.Object);
            commonServices.SetupGet(x => x.Localization).Returns(Mock.Of<ILocalizationService>());
            commonServices.SetupGet(x => x.Settings).Returns(Mock.Of<ISettingService>());
            Localizer localizer = (key, args) => new LocalizedString(key);

            var languageService = new Mock<ILanguageService>();
            languageService.Setup(x => x.GetAllLanguages(It.IsAny<bool>(), It.IsAny<int>())).Returns(new List<Language> { language });

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
            builder.WebHost.UseTestServer();

            var services = builder.Services;
            services.AddHttpContextAccessor();
            services.AddSingleton(workContext.Object);
            services.AddSingleton(Mock.Of<IStoreContext>(x => x.CurrentStore == new Store { Id = 1 }));
            services.AddSingleton(permissions.Object);
            services.AddSingleton(localizer);
            services.AddSingleton(new SmartStore.Core.Domain.Security.SecuritySettings());
            services.AddScoped(sp => new WebViewPageHelper { T = localizer, Services = commonServices.Object });
            services.AddScoped(sp => Mock.Of<SmartStore.Core.Themes.IThemeContext>());

            // The real PluginController; production fills Services and T through Autofac property injection.
            services.AddTransient(sp => new PluginController(
                pluginFinder.Object,
                languageService.Object,
                providerManager.Object,
                new PluginMediator(commonServices.Object, Mock.Of<IComponentContext>()),
                new NullPluginLicenseService())
            {
                Services = commonServices.Object,
                T = localizer
            });
            services.TryAddEnumerable(ServiceDescriptor.Transient<IPostConfigureOptions<Microsoft.AspNetCore.Mvc.MvcOptions>, ChildActionMvcOptionsSetup>());

            // The test assembly first, so its stand-in _AdminLayout replaces the real one.
            services.AddControllersWithViews(o => o.Conventions.Add(new SmartStore.Admin.Infrastructure.AdminAreaConvention()))
                .AddApplicationPart(typeof(PluginConfigurePostTests).Assembly)
                .AddApplicationPart(typeof(PluginController).Assembly);
            services.AddTransient<FakeConfigController>();
            // Where AdminThemedAttribute and the theme view location expander look in the host.
            services.Configure<Microsoft.AspNetCore.Mvc.Razor.RazorViewEngineOptions>(o =>
            {
                o.AreaViewLocationFormats.Insert(0, "/Administration/Views/{1}/{0}.cshtml");
                o.AreaViewLocationFormats.Insert(1, "/Administration/Views/Shared/{0}.cshtml");
            });
            services.Replace(ServiceDescriptor.Transient<IControllerActivator, ServiceBasedControllerActivator>());

            _app = builder.Build();
            _app.MapControllerRoute("areas", "{area:exists}/{controller}/{action}/{id?}");
            await _app.StartAsync();
            _client = _app.GetTestClient();
        }

        [OneTimeTearDown]
        public async Task TearDown()
        {
            _client?.Dispose();
            if (_app != null)
            {
                await _app.DisposeAsync();
            }
            EngineContext.Replace(_previousEngine);
        }

        [Test]
        public async Task Post_to_ConfigurePlugin_reaches_the_plugins_post_Configure_with_the_posted_values()
        {
            FakeConfigController.Calls.Clear();

            var response = await _client.PostAsync("/Admin/Plugin/ConfigurePlugin?systemName=SmartStore.FakePlugin",
                new FormUrlEncodedContent(new Dictionary<string, string> { ["rate"] = "4.5", ["currency"] = "EUR" }));
            var html = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            Assert.That(FakeConfigController.Calls, Is.EqualTo(new[] { "4.5|EUR" }));
            Assert.That(html, Does.Contain("<p id=\"fake-post\">saved 4.5 EUR</p>"));
            Assert.That(html, Does.Not.Contain("fake-get"));
            Assert.That(html, Does.Contain("id=\"test-layout\""));
        }

        [Test]
        public async Task Get_of_ConfigurePlugin_renders_the_plugins_get_Configure()
        {
            FakeConfigController.Calls.Clear();

            var response = await _client.GetAsync("/Admin/Plugin/ConfigurePlugin?systemName=SmartStore.FakePlugin");
            var html = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            Assert.That(html, Does.Contain("<p id=\"fake-get\">settings form</p>"));
            Assert.That(FakeConfigController.Calls, Is.Empty);
        }

        [Test]
        public async Task Post_to_ConfigureProvider_reaches_the_providers_post_Configure_with_the_posted_values()
        {
            FakeConfigController.Calls.Clear();

            var response = await _client.PostAsync("/Admin/Plugin/ConfigureProvider?systemName=SmartStore.FakeProvider",
                new FormUrlEncodedContent(new Dictionary<string, string> { ["rate"] = "7", ["currency"] = "CHF" }));
            var html = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            Assert.That(FakeConfigController.Calls, Is.EqualTo(new[] { "7|CHF" }));
            Assert.That(html, Does.Contain("<p id=\"fake-post\">saved 7 CHF</p>"));
            Assert.That(html, Does.Not.Contain("fake-get"));
        }

        [Test]
        public async Task Get_of_ConfigureProvider_renders_the_providers_get_Configure()
        {
            FakeConfigController.Calls.Clear();

            var response = await _client.GetAsync("/Admin/Plugin/ConfigureProvider?systemName=SmartStore.FakeProvider");
            var html = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            Assert.That(html, Does.Contain("<p id=\"fake-get\">settings form</p>"));
            Assert.That(FakeConfigController.Calls, Is.Empty);
        }
    }
}
