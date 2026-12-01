using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Events;
using SmartStore.Core.IO;
using SmartStore.Core.Logging;
using SmartStore.Core.Themes;
using SmartStore.Web.Framework.Theming;

namespace SmartStore.Web.Framework.Tests.Theming
{
    /// <summary>
    /// Renders views of two test themes in Theming/App/Themes: "Child" inherits "Base".
    /// Base has BaseOnly.cshtml, Overridden.cshtml and the view imports (WebViewPage); Child only overrides Overridden.cshtml.
    /// </summary>
    [TestFixture]
    public class ThemeViewTests
    {
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            // An installed shop: the theme context picks the theme. DatabaseIsInstalled() caches its answer, so reload first.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore";

            var contentRoot = Path.Combine(TestContext.CurrentContext.TestDirectory, "Theming", "App");

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = contentRoot,
                // Runtime compilation takes its references from the application's dependency context.
                ApplicationName = typeof(ThemeViewTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer();

            var env = new Mock<IApplicationEnvironment>();
            env.SetupGet(x => x.ThemesFolder).Returns(new VirtualFolder("~/Themes/", new TestVirtualPathProvider(contentRoot)));
            var themeRegistry = new DefaultThemeRegistry(new Mock<IEventPublisher>().Object, env.Object, false, null, true);

            Assert.That(themeRegistry.GetThemeManifest("Child")?.BaseTheme?.ThemeName, Is.EqualTo("Base"), "test themes loaded");

            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton<IThemeRegistry>(themeRegistry);
            builder.Services.AddScoped<IThemeContext>(sp =>
            {
                // The test picks the working theme per request.
                var themeName = (string)sp.GetRequiredService<IHttpContextAccessor>().HttpContext.Request.Query["theme"];
                var themeContext = new Mock<IThemeContext>();
                themeContext.SetupGet(x => x.CurrentTheme).Returns(themeRegistry.GetThemeManifest(themeName));
                return themeContext.Object;
            });
            builder.Services.AddScoped(sp => new WebViewPageHelper { ThemeContext = sp.GetRequiredService<IThemeContext>() });

            builder.Services.AddControllersWithViews()
                .AddApplicationPart(typeof(ThemeViewTests).Assembly)
                .AddSmartStoreTheming();

            _app = builder.Build();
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

        private Task<string> Render(string action, string theme)
        {
            return _client.GetStringAsync($"/ThemeTest/{action}?theme={theme}");
        }

        [Test]
        public async Task Child_theme_renders_view_only_its_base_theme_has()
        {
            var html = await Render("BaseOnly", "Child");

            Assert.That(html.Trim(), Is.EqualTo("BaseOnly from Base, current theme Child"));
        }

        [Test]
        public async Task Child_theme_renders_its_own_override()
        {
            var html = await Render("Overridden", "Child");

            Assert.That(html.Trim(), Is.EqualTo("Overridden from Child, current theme Child"));
        }

        [Test]
        public async Task Base_theme_renders_its_own_view_not_the_child_override()
        {
            // Same view name, other theme: the view engine's lookup cache must not return the child's file.
            await Render("Overridden", "Child");
            var html = await Render("Overridden", "Base");

            Assert.That(html.Trim(), Is.EqualTo("Overridden from Base"));
        }

        [Test]
        public async Task Child_theme_path_serves_base_theme_file()
        {
            // Explicit path into the child theme, where the file does not exist: the theme file provider serves Base's.
            var html = await Render("ExplicitChildPath", "Child");

            Assert.That(html.Trim(), Is.EqualTo("BaseOnly from Base, current theme Child"));
        }
    }

    /// <summary>
    /// Serves and maps "~/" to the test content root (the default provider maps to the SmartStore.Web folder).
    /// </summary>
    internal class TestVirtualPathProvider : DefaultVirtualPathProvider
    {
        private readonly string _root;

        public TestVirtualPathProvider(string root)
            : base(NullLogger.Instance, new PhysicalFileProvider(root))
        {
            _root = root;
        }

        public override string MapPath(string virtualPath)
        {
            return Path.Combine(_root, virtualPath.TrimStart('~', '/').Replace('/', Path.DirectorySeparatorChar));
        }
    }

    public class ThemeTestController : Controller
    {
        public IActionResult BaseOnly() => View("BaseOnly");

        public IActionResult Overridden() => View("Overridden");

        public IActionResult ExplicitChildPath() => View("~/Themes/Child/Views/Shared/BaseOnly.cshtml");
    }
}
