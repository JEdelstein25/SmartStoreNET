using System.Net;
using System.Threading.Tasks;
using Autofac;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using SmartStore.Admin.Infrastructure;
using SmartStore.Core;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Localization;
using SmartStore.Services;
using SmartStore.Services.Media;
using SmartStore.Web.Framework.Bundling;
using SmartStore.Web.Framework.Theming;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Admin.Tests.Infrastructure
{
    public class AdminRootTestController : Controller
    {
        public IActionResult PluginConfigure() => View();

        public IActionResult DownloadEditor() => View(new DownloadEditorTestModel());
    }

    public class DownloadEditorTestModel
    {
        public int? DownloadId { get; set; }
    }

    /// <summary>
    /// Renders Views/AdminRootTest/PluginConfigure.cshtml, a page like a plugin's configuration view, on the admin root layout
    /// (Administration/Views/Shared/Layouts/_AdminRoot.cshtml), with the real page assets builder and bundling off,
    /// and Views/AdminRootTest/DownloadEditor.cshtml, which renders the admin's Download editor template.
    /// </summary>
    [TestFixture]
    public class AdminRootLayoutTests
    {
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                // Development: one script or link tag per asset instead of bundles.
                EnvironmentName = Environments.Development
            });
            // TestServer disallows synchronous writes to the response, as Kestrel does.
            builder.WebHost.UseTestServer();

            var language = new Language { LanguageCulture = "en-US", UniqueSeoCode = "en" };
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingLanguage).Returns(language);
            workContext.SetupGet(x => x.IsAdmin).Returns(true);
            var storeContext = new Mock<IStoreContext>();
            storeContext.SetupGet(x => x.CurrentStore).Returns(new Store { Id = 1 });
            // The Download editor template resolves these through ICommonServices.
            var containerBuilder = new ContainerBuilder();
            containerBuilder.RegisterInstance(new MediaSettings());
            containerBuilder.RegisterInstance(new CatalogSettings());
            containerBuilder.RegisterInstance(Mock.Of<IDownloadService>()).As<IDownloadService>();
            var commonServices = new Mock<ICommonServices>();
            commonServices.SetupGet(x => x.WorkContext).Returns(workContext.Object);
            commonServices.SetupGet(x => x.Container).Returns(containerBuilder.Build());
            commonServices.SetupGet(x => x.MediaService).Returns(Mock.Of<IMediaService>());
            Localizer localizer = (key, args) => new LocalizedString(key);

            var services = builder.Services;
            services.AddHttpContextAccessor();
            services.AddSingleton(workContext.Object);
            services.AddSingleton(storeContext.Object);
            services.AddSingleton(localizer);
            services.AddSingleton(Mock.Of<ILocalizationFileResolver>());
            services.AddSingleton<BundleCollection>();
            services.AddScoped<IBundleBuilder, BundleBuilder>();
            services.AddScoped<IPageAssetsBuilder>(sp => new PageAssetsBuilder(
                new SeoSettings(),
                sp.GetRequiredService<IHttpContextAccessor>(),
                sp.GetRequiredService<IWebHostEnvironment>(),
                storeContext.Object,
                sp.GetRequiredService<IBundleBuilder>(),
                sp.GetRequiredService<BundleCollection>(),
                null));
            services.AddScoped(sp => new WebViewPageHelper { T = localizer, Services = commonServices.Object });
            services.AddTransient<ComponentRenderer<Window>, WindowRenderer>();
            services.AddScoped(sp => Mock.Of<SmartStore.Core.Themes.IThemeContext>());
            services.AddSingleton(Mock.Of<IMediaTypeResolver>());

            services.AddControllersWithViews()
                .AddApplicationPart(typeof(AdminMenu).Assembly)
                .AddApplicationPart(typeof(AdminRootLayoutTests).Assembly);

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
        }

        [Test]
        public async Task Layout_loads_the_grid_assets_and_renders_the_end_zone_after_the_scripts()
        {
            var response = await _client.GetAsync("/AdminRootTest/PluginConfigure");
            var html = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);

            var gridCss = html.IndexOf("<link href=\"/Content/vendors/tabulator/tabulator_bootstrap4.min.css\" rel=\"stylesheet\" type=\"text/css\" />");
            var adminTheme = html.IndexOf("/Administration/Content/theme.scss");
            var tabulator = html.IndexOf("<script src=\"/Content/vendors/tabulator/tabulator.min.js\"></script>");
            var gridScript = html.IndexOf("<script src=\"/Scripts/smartstore.grid.js\"></script>");
            var body = html.IndexOf("<p id=\"page-body\">configure</p>");
            var window = html.IndexOf("id=\"rate-window\"");
            var endScript = html.IndexOf("<script id=\"end-zone-script\">");
            var bodyEnd = html.IndexOf("</body>");

            Assert.Multiple(() =>
            {
                Assert.That(gridCss, Is.GreaterThan(0), "Tabulator stylesheet");
                Assert.That(html, Does.Contain("<link href=\"/Content/smartstore.grid.css\" rel=\"stylesheet\" type=\"text/css\" />"));
                // The admin theme comes after the grid's base styles, so _grid.scss overrides them.
                Assert.That(adminTheme, Is.GreaterThan(gridCss));
                Assert.That(tabulator, Is.GreaterThan(body), "Tabulator script in the page foot");
                Assert.That(gridScript, Is.GreaterThan(tabulator));
                Assert.That(html, Does.Contain("<script src=\"/Scripts/smartstore.treeview.js\"></script>"));

                // The window and the page's script went to the "end" zone: after the scripts they use, before </body>.
                Assert.That(window, Is.GreaterThan(gridScript), "window in the end zone");
                Assert.That(html, Does.Contain("<div id=\"rate-grid\"></div>"));
                Assert.That(endScript, Is.GreaterThan(gridScript), "end zone content");
                Assert.That(bodyEnd, Is.GreaterThan(endScript));
                Assert.That(html.LastIndexOf("id=\"rate-window\""), Is.EqualTo(window), "rendered once, not also inline");

                Assert.That(html, Does.Not.Contain("telerik").IgnoreCase);
            });
        }

        [Test]
        public async Task Download_editor_template_renders()
        {
            // A property named Path in the template hid RazorPageBase.Path, and the page factory threw on creating the view.
            var response = await _client.GetAsync("/AdminRootTest/DownloadEditor");
            var html = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Contain("class=\"form-row flex-nowrap download-editor\""));
                // The uploader gets the template's default path ("download"), not the view's file path.
                Assert.That(html, Does.Contain("<div class=\"file-uploader-stub\" data-path=\"download\"></div>"));
            });
        }
    }
}
