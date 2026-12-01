using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.IO;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Tests.Theming;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.UI
{
    /// <summary>
    /// Renders UI/App/Views/WidgetTest/Zone.cshtml, whose widget zone gets a view component, a partial view and two route widgets
    /// (controller actions that run as child actions), and which calls one action directly with <c>Html.ActionAsync</c>.
    /// </summary>
    [TestFixture]
    public class WidgetZoneTests
    {
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;
        private string _rootPath;
        private string _appDataPath;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            var contentRoot = Path.Combine(TestContext.CurrentContext.TestDirectory, "UI", "App");
            _rootPath = Path.Combine(Path.GetTempPath(), "sm-widgetzones-" + Path.GetRandomFileName());
            _appDataPath = Path.Combine(_rootPath, "App_Data");
            Directory.CreateDirectory(_appDataPath);

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = contentRoot,
                // Runtime compilation takes its references from the application's dependency context.
                ApplicationName = typeof(WidgetZoneTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer();

            var env = new Mock<IApplicationEnvironment>();
            env.SetupGet(x => x.AppDataFolder).Returns(new VirtualFolder("~/App_Data/", new TestVirtualPathProvider(_rootPath)));

            builder.Services.AddHttpContextAccessor();
            builder.Services.AddMemoryCache();
            builder.Services.AddSingleton(env.Object);
            builder.Services.AddScoped<IWidgetProvider, WidgetProvider>();
            builder.Services.AddScoped<IWidgetSelector, ProviderWidgetSelector>();
            builder.Services.AddTransient<IPostConfigureOptions<MvcOptions>, ChildActionMvcOptionsSetup>();

#pragma warning disable ASPDEPR003 // Runtime compilation, as theme and plugin views use it (AddSmartStoreTheming).
            builder.Services.AddControllersWithViews()
                .AddApplicationPart(typeof(WidgetZoneTests).Assembly)
                // The WidgetsByZone view component. A host must add the framework as an application part too.
                .AddApplicationPart(typeof(WidgetsByZoneViewComponent).Assembly)
                .AddRazorRuntimeCompilation();
#pragma warning restore ASPDEPR003

            _app = builder.Build();
            _app.MapControllerRoute("areas", "{area:exists}/{controller}/{action}");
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

            Directory.Delete(_rootPath, true);
        }

        [Test]
        public async Task Zone_renders_component_partial_and_route_widgets_in_order()
        {
            var response = await _client.GetAsync("/WidgetTest/Zone");
            var html = await response.Content.ReadAsStringAsync();

            Assert.That((int)response.StatusCode, Is.EqualTo(200), html);

            var component = html.IndexOf("<p class=\"component-widget\">from a view component</p>");
            var partial = html.IndexOf("<p class=\"partial-widget\">from a partial</p>");
            // The model object in the route values binds to the action's parameter; the area comes from the route values.
            var route = html.IndexOf("<p class=\"route-widget\">from a route widget (area 'Plugin', parent Zone)</p>");
            var content = html.IndexOf("<b>from a content widget</b>");

            Assert.Multiple(() =>
            {
                Assert.That(component, Is.GreaterThan(0), html);
                Assert.That(partial, Is.GreaterThan(component), html);
                Assert.That(route, Is.GreaterThan(partial), html);
                Assert.That(content, Is.GreaterThan(route), html);
                Assert.That(html, Does.Contain("<direct><b>direct child action</b></direct>"));
                // Child actions do not write to the response themselves.
                Assert.That(html.TrimStart(), Does.StartWith("<main>"));
            });
        }

        [Test]
        public async Task Zone_renders_nothing_with_nowidgets()
        {
            var html = await _client.GetStringAsync("/WidgetTest/Zone?nowidgets=1");

            Assert.That(html, Does.Contain("<main></main>"));
        }

        [Test]
        public async Task Known_widget_zones_reload_when_the_file_changes()
        {
            using var scope = _app.Services.CreateScope();
            var provider = scope.ServiceProvider.GetRequiredService<IWidgetProvider>();
            var file = Path.Combine(_appDataPath, "widgetzones.json");

            Assert.That((object)provider.GetAllKnownWidgetZones(), Is.Null, "no file");

            File.WriteAllText(file, "{ \"zones\": [ \"first\" ] }");
            await WaitFor(() => (string)provider.GetAllKnownWidgetZones()?.zones[0] == "first");

            File.WriteAllText(file, "{ \"zones\": [ \"second\" ] }");
            await WaitFor(() => (string)provider.GetAllKnownWidgetZones()?.zones[0] == "second");
        }

        private static async Task WaitFor(System.Func<bool> condition)
        {
            // The file provider reports changes asynchronously.
            for (var i = 0; i < 100 && !condition(); i++)
            {
                await Task.Delay(100);
            }

            Assert.That(condition(), Is.True);
        }
    }

    public class WidgetTestModel
    {
        public string Text { get; set; }
    }

    /// <summary>
    /// Returns the request's registered widgets, as SmartStore.Web's DefaultWidgetSelector does after the plugin and topic widgets.
    /// </summary>
    internal class ProviderWidgetSelector : IWidgetSelector
    {
        private readonly IWidgetProvider _widgetProvider;

        public ProviderWidgetSelector(IWidgetProvider widgetProvider)
        {
            _widgetProvider = widgetProvider;
        }

        public IEnumerable<WidgetInfo> GetWidgets(string widgetZone, object model)
        {
            return _widgetProvider.GetWidgets(widgetZone) ?? new List<WidgetInfo>();
        }
    }

    public class WidgetTestController : Controller
    {
        private readonly IWidgetProvider _widgetProvider;

        public WidgetTestController(IWidgetProvider widgetProvider)
        {
            _widgetProvider = widgetProvider;
        }

        public IActionResult Zone()
        {
            _widgetProvider.RegisterWidget("test_zone", new ComponentWidget("TestWidget", new { text = "from a view component" }));
            _widgetProvider.RegisterWidget("test_zone", new PartialViewWidget("_PartialWidget", "from a partial"));
            _widgetProvider.RegisterAction("test_zone", "RouteWidget", "PluginWidget", new { area = "Plugin", model = new WidgetTestModel { Text = "from a route widget" } });
            _widgetProvider.RegisterAction(new System.Text.RegularExpressions.Regex("^test_"), "ContentWidget", "WidgetTest", new { text = "from a content widget" });

            return View();
        }

        public IActionResult ContentWidget(string text)
        {
            Assert.That(ControllerContext.IsChildAction(), Is.True);
            return Content($"<b>{text}</b>", "text/html");
        }
    }

    [Area("Plugin")]
    public class PluginWidgetController : Controller
    {
        public IActionResult RouteWidget(WidgetTestModel model)
        {
            ViewBag.Parent = ControllerContext.GetParentViewContext()?.RouteData.Values["action"];
            return PartialView("~/Views/WidgetTest/RouteWidget.cshtml", model);
        }
    }

    public class TestWidgetViewComponent : ViewComponent
    {
        public IViewComponentResult Invoke(string text) => View(model: text);
    }
}
