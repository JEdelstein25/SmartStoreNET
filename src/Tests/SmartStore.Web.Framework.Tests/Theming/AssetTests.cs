using System;
using System.Dynamic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Caching;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Domain.Themes;
using SmartStore.Core.Events;
using SmartStore.Core.IO;
using SmartStore.Core.Themes;
using SmartStore.Services.Themes;
using SmartStore.Web.Framework.Bundling;
using SmartStore.Web.Framework.Theming.Assets;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.Theming
{
    /// <summary>
    /// Serves the test app in Theming/App through the asset pipeline: Sass stylesheets of the test themes
    /// ("Child" inherits "Base"), bundles, and the static files of themes and plugins.
    /// </summary>
    [TestFixture]
    public class AssetTests
    {
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;
        private string _tenantRoot;

        // The theme variables the (mocked) database holds for the Child theme in store 1.
        private string _childBrand;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            // An installed shop: the theme context picks the theme. DatabaseIsInstalled() caches its answer, so reload first.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore";

            var contentRoot = Path.Combine(TestContext.CurrentContext.TestDirectory, "Theming", "App");
            _tenantRoot = Path.Combine(Path.GetTempPath(), "sm-asset-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tenantRoot);

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = contentRoot,
                // Production: bundling and minification are on.
                EnvironmentName = "Production"
            });
            builder.WebHost.UseTestServer();

            var env = new Mock<IApplicationEnvironment>();
            env.SetupGet(x => x.ThemesFolder).Returns(new VirtualFolder("~/Themes/", new TestVirtualPathProvider(contentRoot)));
            env.SetupGet(x => x.TenantFolder).Returns(new VirtualFolder("~/", new TestVirtualPathProvider(_tenantRoot)));
            var themeRegistry = new DefaultThemeRegistry(new Mock<IEventPublisher>().Object, env.Object, false, null, true);

            var themeVars = new Mock<IThemeVariablesService>();
            themeVars.Setup(x => x.GetThemeVariables("Child", 1)).Returns(() =>
            {
                var vars = new ExpandoObject();
                ((System.Collections.Generic.IDictionary<string, object>)vars)["brand"] = _childBrand;
                return vars;
            });

            var services = builder.Services;
            services.AddSmartStoreAssets();
            services.AddSingleton<IThemeRegistry>(themeRegistry);
            services.AddSingleton(env.Object);
            services.AddSingleton(themeVars.Object);
            services.AddSingleton<ICacheManager>(new NullCache());
            services.AddSingleton(new ThemeSettings { AssetCachingEnabled = 2 });
            services.AddScoped<IThemeContext>(sp =>
            {
                // The test picks the working theme per request.
                var themeName = (string)sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.Request.Query["theme"];
                var themeContext = new Mock<IThemeContext>();
                themeContext.SetupGet(x => x.CurrentTheme).Returns(themeRegistry.GetThemeManifest(themeName ?? "Base"));
                return themeContext.Object;
            });
            services.AddScoped(sp =>
            {
                var storeContext = new Mock<IStoreContext>();
                storeContext.SetupGet(x => x.CurrentStore).Returns(new Store { Id = 1 });
                return storeContext.Object;
            });
            services.AddScoped<IAssetCache, DefaultAssetCache>();

            _app = builder.Build();
            _app.UseSmartStoreAssets();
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

            try { Directory.Delete(_tenantRoot, true); } catch { }
        }

        [Test]
        public async Task Theme_stylesheet_compiles_with_the_working_themes_variable_override()
        {
            _childBrand = "#123456";

            // The Child theme has no theme.scss: it inherits Base's, which imports the theme variables and _partial.scss.
            var childCss = await _client.GetStringAsync("/Themes/Child/Content/theme.scss?theme=Child");
            var baseCss = await _client.GetStringAsync("/Themes/Base/Content/theme.scss?theme=Base");

            Assert.That(childCss, Does.Contain(".brand{color:#123456}"));
            Assert.That(childCss, Does.Contain("\"child\""), "Child's _partial.scss overrides Base's");
            Assert.That(baseCss, Does.Contain(".brand{color:#111}"));
            Assert.That(baseCss, Does.Contain("\"base\""));
        }

        [Test]
        public async Task Base_theme_stylesheet_reads_the_working_child_themes_files()
        {
            _childBrand = "#123456";

            // Flex's Head.cshtml links "~/Themes/Flex/Content/theme.scss" for every theme based on Flex.
            var css = await _client.GetStringAsync("/Themes/Base/Content/theme.scss?theme=Child");

            Assert.That(css, Does.Contain("#123456"));
            Assert.That(css, Does.Contain("\"child\""));
        }

        [Test]
        public async Task Changed_theme_variable_replaces_the_cached_stylesheet()
        {
            _childBrand = "#123456";
            var before = await _client.GetStringAsync("/Themes/Child/Content/theme.scss?theme=Child");

            Assert.That(Directory.EnumerateFiles(_tenantRoot, "asset.css", SearchOption.AllDirectories).Any(), "written to the asset cache");

            _childBrand = "#abcdef";
            var after = await _client.GetStringAsync("/Themes/Child/Content/theme.scss?theme=Child");

            Assert.That(before, Does.Contain("#123456"));
            Assert.That(after, Does.Contain("#abcdef"));
            Assert.That(after, Does.Not.Contain("#123456"));
        }

        [Test]
        public async Task Validation_request_answers_a_Sass_error_with_its_message()
        {
            var response = await _client.GetAsync("/Themes/Base/Content/broken.scss?theme=Base&validate");
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
            Assert.That(body, Does.Contain("Undefined variable"));
        }

        [Test]
        public async Task Bundle_url_from_bundle_builder_returns_concatenated_scripts_in_order()
        {
            string tag;
            using (var scope = _app.Services.CreateScope())
            {
                var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
                var bundleBuilder = new BundleBuilder(
                    new Lazy<IStoreContext>(() => scope.ServiceProvider.GetRequiredService<IStoreContext>()),
                    new Lazy<IWorkContext>(() => new Mock<IWorkContext>().Object),
                    new Lazy<IThemeContext>(() => scope.ServiceProvider.GetRequiredService<IThemeContext>()),
                    scope.ServiceProvider.GetRequiredService<BundleCollection>(),
                    new HttpContextAccessor { HttpContext = httpContext });

                tag = bundleBuilder.Build(BundleType.Script, new[] { "~/Scripts/second.js", "~/Scripts/first.js" });
            }

            var src = Regex.Match(tag, "<script src=\"([^\"]+)\"></script>").Groups[1].Value;
            Assert.That(src, Does.StartWith("/bundles/js/"), tag);

            var response = await _client.GetAsync(src);
            var js = await response.Content.ReadAsStringAsync();

            Assert.That(response.Content.Headers.ContentType.MediaType, Is.EqualTo("text/javascript"));
            Assert.That(js, Does.Contain("second=2"));
            Assert.That(js, Does.Contain("first=1"));
            Assert.That(js.IndexOf("second=2"), Is.LessThan(js.IndexOf("first=1")), "files in the order given");
        }

        [Test]
        public async Task Style_bundle_resolves_relative_urls_from_each_files_folder()
        {
            _app.Services.GetRequiredService<BundleCollection>().Add(
                new StyleBundle("~/css/test").Include("~/Plugins/TestPlugin/Content/public.css", "~/Themes/Base/Content/theme.scss"));

            var css = await _client.GetStringAsync("/css/test?theme=Base");

            Assert.That(css, Does.Contain("url(\"/Plugins/TestPlugin/Content/images/bg.png\")"));
            Assert.That(css, Does.Contain(".brand{color:#111}"));
        }

        [TestCase("/Plugins/TestPlugin/Content/public.css", HttpStatusCode.OK)]
        [TestCase("/Themes/Base/Content/images/logo.svg", HttpStatusCode.OK)]
        // Theme inheritance: Child has no images folder.
        [TestCase("/Themes/Child/Content/images/logo.svg", HttpStatusCode.OK)]
        [TestCase("/Themes/Base/Views/_ViewImports.cshtml", HttpStatusCode.NotFound)]
        [TestCase("/Themes/Child/theme.config", HttpStatusCode.NotFound)]
        [TestCase("/Scripts/first.js", HttpStatusCode.NotFound)]
        public async Task Static_files_of_themes_and_plugin_content_are_served(string path, HttpStatusCode expected)
        {
            var response = await _client.GetAsync(path);

            Assert.That(response.StatusCode, Is.EqualTo(expected));
        }
    }

    /// <summary>
    /// Compiles the shipped stylesheets of SmartStore.Web with Dart Sass, so SCSS that only LibSass accepted fails here.
    /// </summary>
    [TestFixture]
    public class ShippedStylesheetTests
    {
        private static string FindWebRoot()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Presentation", "SmartStore.Web", "Themes")))
            {
                dir = dir.Parent;
            }

            return dir == null ? null : Path.Combine(dir.FullName, "src", "Presentation", "SmartStore.Web");
        }

        [TestCase("/Themes/Flex/Content/theme.scss", "Flex")]
        [TestCase("/Themes/Flex/Content/theme-rtl.scss", "Flex")]
        [TestCase("/Administration/Content/theme.scss", null)]
        [TestCase("/Administration/Content/theme-rtl.scss", null)]
        public void Shipped_stylesheet_compiles(string path, string themeName)
        {
            var webRoot = FindWebRoot();
            if (webRoot == null)
            {
                Assert.Ignore("SmartStore.Web sources not found above the test directory.");
            }

            var themeVars = new StringBuilder();
            if (themeName != null)
            {
                var env = new Mock<IApplicationEnvironment>();
                env.SetupGet(x => x.ThemesFolder).Returns(new VirtualFolder("~/Themes/", new TestVirtualPathProvider(webRoot)));
                var themeRegistry = new DefaultThemeRegistry(new Mock<IEventPublisher>().Object, env.Object, false, null, true);

                // The theme.config defaults, as ThemeVarsRepository writes them when the database has no values.
                foreach (var v in themeRegistry.GetThemeManifest(themeName).Variables.Values.Where(x => x.DefaultValue.HasValue()))
                {
                    themeVars.Append('$').Append(v.Name).Append(": ").Append(v.DefaultValue).Append(";\n");
                }
            }

            using (var compiler = new DartSassCompiler(new PhysicalFileProvider(webRoot)))
            {
                var result = compiler.Compile(path, new SassCompileContext { ThemeVars = () => themeVars.ToString() }, true);

                Assert.That(result.Css.Length, Is.GreaterThan(10_000));
                Assert.That(result.Dependencies, Has.Some.EndsWith(path));
            }
        }
    }
}
