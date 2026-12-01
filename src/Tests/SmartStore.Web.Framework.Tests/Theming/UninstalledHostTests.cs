using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Events;
using SmartStore.Core.IO;
using SmartStore.Core.Themes;
using SmartStore.Services.Themes;
using SmartStore.Web.Framework.Bundling;
using SmartStore.Web.Framework.Theming;
using SmartStore.Web.Framework.Theming.Assets;

namespace SmartStore.Web.Framework.Tests.Theming
{
    /// <summary>
    /// A host before the shop is installed (DataSettings without a connection): views are found by name and
    /// stylesheets compile without the theme context, the store or the theme variables, which read the database.
    /// Resolving any of those throws here, as it does on a real uninstalled host.
    /// </summary>
    [TestFixture]
    public class UninstalledHostTests
    {
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            // DatabaseIsInstalled() caches its answer; an earlier fixture may have cached "installed".
            DataSettings.Reload();
            DataSettings.Current.Reset();
            Assert.That(DataSettings.DatabaseIsInstalled(), Is.False, "not installed");

            var contentRoot = Path.Combine(TestContext.CurrentContext.TestDirectory, "Theming", "App");

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = contentRoot,
                ApplicationName = typeof(UninstalledHostTests).Assembly.GetName().Name,
                EnvironmentName = "Production"
            });
            builder.WebHost.UseTestServer();

            var env = new Mock<IApplicationEnvironment>();
            env.SetupGet(x => x.ThemesFolder).Returns(new VirtualFolder("~/Themes/", new TestVirtualPathProvider(contentRoot)));
            var themeRegistry = new DefaultThemeRegistry(new Mock<IEventPublisher>().Object, env.Object, false, null, true);

            var services = builder.Services;
            services.AddSmartStoreAssets();
            services.AddSingleton<IThemeRegistry>(themeRegistry);
            services.AddSingleton<ICacheManager>(new NullCache());
            services.AddSingleton(DefaultAssetCache.Null);
            services.AddScoped<IThemeContext>(_ => throw new InvalidOperationException("The theme context reads the database."));
            services.AddScoped<IStoreContext>(_ => throw new InvalidOperationException("The store context reads the database."));
            services.AddScoped<IThemeVariablesService>(_ => throw new InvalidOperationException("Theme variables are in the database."));
            // Before install the registrar does not inject the helper's properties.
            services.AddScoped(_ => new WebViewPageHelper());

            services.AddControllersWithViews()
                .AddApplicationPart(typeof(UninstalledHostTests).Assembly)
                .AddSmartStoreTheming();

            _app = builder.Build();
            _app.UseSmartStoreAssets();
            _app.MapControllerRoute("default", "{controller}/{action}");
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

            DataSettings.Reload();
        }

        [Test]
        public async Task View_found_by_name_renders()
        {
            var response = await _client.GetAsync("/UninstalledTest/Index");
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body.Trim(), Is.EqualTo("Index from the app's views, theme none"));
        }

        [Test]
        public async Task Admin_stylesheet_compiles()
        {
            var response = await _client.GetAsync("/Administration/Content/theme.scss");
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body, Does.Contain(".admin{color:#345678}"));
        }

        [Test]
        public async Task Theme_stylesheet_compiles_with_its_themes_default_variables()
        {
            // Child's theme.config sets brand; the request's ?theme= override is ignored, it needs the theme context.
            var response = await _client.GetAsync("/Themes/Child/Content/theme.scss?theme=Base&storeId=1");
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body, Does.Contain(".brand{color:#234567}"));
            Assert.That(body, Does.Contain("\"child\""), "Child's _partial.scss");
        }
    }

    public class UninstalledTestController : Controller
    {
        public IActionResult Index() => View();
    }
}
