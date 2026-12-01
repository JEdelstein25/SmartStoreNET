using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Localization;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Web.Framework.Tests.UI
{
    /// <summary>
    /// A host page renders a child action of another controller and area with <c>Html.ActionAsync</c> (UI/App/Views/ChildRoute).
    /// Links generated inside the child resolve against the child's controller and area, as in MVC 5, and the host's route values
    /// are the same after the child returns.
    /// </summary>
    [TestFixture]
    public class ChildActionRoutingTests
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
                ApplicationName = typeof(ChildActionRoutingTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer();

            builder.Services.AddSingleton(new LocalizationSettings { SeoFriendlyUrlsForLanguagesEnabled = true });
            builder.Services.AddTransient<IPostConfigureOptions<MvcOptions>, ChildActionMvcOptionsSetup>();
            builder.Services.AddSmartRouting();

#pragma warning disable ASPDEPR003 // Runtime compilation, as theme and plugin views use it (AddSmartStoreTheming).
            builder.Services.AddControllersWithViews()
                .AddApplicationPart(typeof(ChildActionRoutingTests).Assembly)
                .AddRazorRuntimeCompilation();
#pragma warning restore ASPDEPR003

            _app = builder.Build();
            _app.UseRouting();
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

        [TestCase("", "", TestName = "Child action of an area links to its own controller and area")]
        [TestCase("/de", "de", TestName = "Child action of an area keeps the SEO code of a /de/ request")]
        public async Task Child_action_of_an_area_links_to_its_own_controller_and_area(string prefix, string culture)
        {
            var html = await Get(prefix + "/ChildRouteHost/Index");

            Assert.Multiple(() =>
            {
                // Url.Action("X") in the child's view and in its controller.
                Assert.That(html, Does.Contain($"<view>{prefix}/plugin/childroutelinks/x</view>"));
                Assert.That(html, Does.Contain($"<controller>{prefix}/plugin/childroutelinks/x</controller>"));
                Assert.That(html, Does.Contain($"<values>Plugin|ChildRouteLinks|Links|{culture}</values>"));
                // The host's route values and links after the child returned.
                Assert.That(html, Does.Contain($"<parent>|ChildRouteHost|Index|{culture}|{prefix}/childroutehost/y</parent>"));
            });
        }

        [TestCase("", "", TestName = "Child action without area in an area page links without the area")]
        [TestCase("/de", "de", TestName = "Child action without area in an area page keeps the SEO code of a /de/ request")]
        public async Task Child_action_without_area_in_an_area_page_links_without_the_area(string prefix, string culture)
        {
            var html = await Get(prefix + "/Admin/ChildRouteAdminHost/Index");

            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Contain($"<view>{prefix}/childroutehost/x</view>"));
                Assert.That(html, Does.Contain($"<values>|ChildRouteHost|Plain|{culture}</values>"));
                Assert.That(html, Does.Contain($"<parent>Admin|ChildRouteAdminHost|Index|{culture}|{prefix}/admin/childrouteadminhost/y</parent>"));
            });
        }

        [Test]
        public async Task Child_action_takes_a_deep_model_object_from_the_parent_without_validating_it()
        {
            // Like the search result the catalog pages pass to Search.Filters: entity graphs nest deeper than MvcOptions.MaxValidationDepth.
            var html = await Get("/ChildRouteHost/ModelHost");

            Assert.That(html, Does.Contain("<child>40</child>"));
        }
    }

    public class ChildRouteNode
    {
        // A validator, so that MVC validates the graph, as it does entities.
        [StringLength(10)]
        public string Name { get; set; }

        public ChildRouteNode Next { get; set; }

        public static ChildRouteNode Chain(int length)
        {
            ChildRouteNode node = null;
            for (var i = 0; i < length; i++)
            {
                node = new ChildRouteNode { Next = node };
            }
            return node;
        }
    }

    public class ChildRouteHostController : Controller
    {
        public IActionResult ModelHost() => View("~/Views/ChildRoute/ModelHost.cshtml");

        public IActionResult Echo(ChildRouteNode model)
        {
            var length = 0;
            for (var node = model; node != null; node = node.Next)
            {
                length++;
            }
            return Content(length.ToString());
        }

        public IActionResult Index()
        {
            ViewBag.ChildAction = "Links";
            ViewBag.ChildController = "ChildRouteLinks";
            ViewBag.ChildArea = "Plugin";
            return View("~/Views/ChildRoute/Host.cshtml");
        }

        public IActionResult Plain()
        {
            return PartialView("~/Views/ChildRoute/Links.cshtml");
        }

        // Link targets: endpoint routing generates links to existing actions only.
        public IActionResult X() => Content("x");

        public IActionResult Y() => Content("y");
    }

    [Area("Admin")]
    public class ChildRouteAdminHostController : Controller
    {
        public IActionResult Index()
        {
            ViewBag.ChildAction = "Plain";
            ViewBag.ChildController = "ChildRouteHost";
            ViewBag.ChildArea = "";
            return View("~/Views/ChildRoute/Host.cshtml");
        }

        public IActionResult Y() => Content("y");
    }

    [Area("Plugin")]
    public class ChildRouteLinksController : Controller
    {
        public IActionResult Links()
        {
            ViewBag.ControllerUrl = Url.Action("X");
            return PartialView("~/Views/ChildRoute/Links.cshtml");
        }

        public IActionResult X() => Content("x");
    }
}
