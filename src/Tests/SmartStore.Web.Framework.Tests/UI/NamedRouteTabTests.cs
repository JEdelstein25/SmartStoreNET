using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Localization;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Routing;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.UI
{
    /// <summary>
    /// A tab added to an admin page with only a route name and an action, as plugins do from a <c>TabStripCreated</c> handler:
    /// <c>.Route("SmartStore.GoogleMerchantCenter", new { action = "ProductEditTab", productId })</c>. The named route supplies
    /// the controller and area, not the page the tab renders on.
    /// </summary>
    [TestFixture]
    public class NamedRouteTabTests
    {
        private WebApplication _app;
        private HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            // The "seocode" constraint matches only with an installed database. DatabaseIsInstalled() caches its answer.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore";
            LocalizedRoute.ClearSeoFriendlyUrlsCachedValue();

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "UI", "App"),
                ApplicationName = typeof(NamedRouteTabTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer();

            builder.Services.AddSingleton(new Mock<ILocalizationService>().Object);
            builder.Services.AddTransient<ComponentRenderer<TabStrip>, TabStripRenderer>();
            builder.Services.AddSingleton(new LocalizationSettings { SeoFriendlyUrlsForLanguagesEnabled = true });
            builder.Services.AddTransient<IPostConfigureOptions<MvcOptions>, ChildActionMvcOptionsSetup>();
            builder.Services.AddSmartRouting();

#pragma warning disable ASPDEPR003 // Runtime compilation, as theme and plugin views use it (AddSmartStoreTheming).
            builder.Services.AddControllersWithViews()
                .AddApplicationPart(typeof(NamedRouteTabTests).Assembly)
                .AddRazorRuntimeCompilation();
#pragma warning restore ASPDEPR003

            _app = builder.Build();
            _app.UseRouting();
            // A plugin's admin route (GoogleMerchantCenter's RouteProvider) and a localized one: neither has {controller} or {area}.
            _app.MapAreaControllerRoute("Test.TabPlugin", "TabPlugin", "Plugins/Test.TabPlugin/{action}", new { controller = "TabPlugin", action = "Configure" });
            _app.MapLocalizedRoute("Test.TabPluginLocalized", "tabplugin/{action}", new { area = "TabPlugin", controller = "TabPlugin", action = "Configure" });
            _app.MapLocalizedRoute("areas", "{area:exists}/{controller}/{action}");
            _app.MapLocalizedRoute("default", "{controller}/{action}");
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

            LocalizedRoute.ClearSeoFriendlyUrlsCachedValue();
            DataSettings.Reload();
        }

        private async Task<string> Get(string path)
        {
            var response = await _client.GetAsync(path);
            var html = await response.Content.ReadAsStringAsync();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            return html;
        }

        private static string Tab(string url) =>
            $"<a class=\"nav-link\" href=\"#tab-plugin\" data-ajax-url=\"{url}\" data-toggle=\"tab\"><span class=\"tab-caption\">Plugin</span></a>";

        [TestCase("", TestName = "Tab with a route name and an action links to the route's controller and area")]
        [TestCase("/de", TestName = "Tab with a route name and an action links to the route's controller and area in a /de/ request")]
        public async Task Tab_with_route_name_and_action_links_to_the_routes_controller_and_area(string prefix)
        {
            var html = await Get(prefix + "/Admin/NamedRouteTabs/Edit");

            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Contain(Tab("/plugins/test.tabplugin/productedittab?productId=7")));
                // A localized named route keeps the request's SEO code.
                Assert.That(html, Does.Contain($"<localized>{prefix}/tabplugin/productedittab?productId=7</localized>"));
                // A plain action/controller tab still links relative to the page.
                Assert.That(html, Does.Contain($"<plain>{prefix}/admin/namedroutetabs/other</plain>"));
            });
        }

        [TestCase("", TestName = "Tab with a route name and an action in a child action links to the route's controller and area")]
        [TestCase("/de", TestName = "Tab with a route name and an action in a child action keeps the SEO code of a /de/ request")]
        public async Task Tab_with_route_name_and_action_in_a_child_action(string prefix)
        {
            var html = await Get(prefix + "/NamedRouteTabsHost/Index");

            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Contain(Tab("/plugins/test.tabplugin/productedittab?productId=7")));
                Assert.That(html, Does.Contain($"<localized>{prefix}/tabplugin/productedittab?productId=7</localized>"));
                Assert.That(html, Does.Contain($"<plain>{prefix}/admin/namedroutetabs/other</plain>"));
                Assert.That(html, Does.Contain($"<parent>|NamedRouteTabsHost|Index|{prefix.TrimStart('/')}|{prefix}/namedroutetabshost/y</parent>"));
            });
        }
    }

    [Area("Admin")]
    public class NamedRouteTabsController : Controller
    {
        public IActionResult Edit()
        {
            var html = HttpContext.RequestServices.GetRequiredService<IHtmlHelper<object>>();
            var viewContext = new ViewContext(ControllerContext, new NullView(), new ViewDataDictionary<object>(ViewData), TempData, TextWriter.Null, new HtmlHelperOptions());
            ((IViewContextAware)html).Contextualize(viewContext);

            var tabs = html.SmartStore().TabStrip()
                .Name("product-edit")
                .Items(x =>
                {
                    x.Add().Name("tab-plugin").Text("Plugin").Route("Test.TabPlugin", new { action = "ProductEditTab", productId = 7 }).Ajax();
                })
                .ToHtmlString();

            var localized = new Tab();
            localized.Route("Test.TabPluginLocalized", new { action = "ProductEditTab", productId = 7 });

            var plain = new Tab();
            plain.Action("Other", "NamedRouteTabs", null);

            return Content($"{tabs}<localized>{localized.GenerateUrl(ControllerContext)}</localized><plain>{plain.GenerateUrl(ControllerContext)}</plain>");
        }

        public IActionResult Other() => Content("other");

        private class NullView : IView
        {
            public string Path => string.Empty;

            public Task RenderAsync(ViewContext context) => Task.CompletedTask;
        }
    }

    public class NamedRouteTabsHostController : Controller
    {
        public IActionResult Index()
        {
            ViewBag.ChildAction = "Edit";
            ViewBag.ChildController = "NamedRouteTabs";
            ViewBag.ChildArea = "Admin";
            return View("~/Views/ChildRoute/Host.cshtml");
        }

        public IActionResult Y() => Content("y");
    }

    [Area("TabPlugin")]
    public class TabPluginController : Controller
    {
        public IActionResult ProductEditTab(int productId) => Content(productId.ToString());
    }
}
