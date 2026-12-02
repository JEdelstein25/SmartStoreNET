using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.DevTools.Filters;
using SmartStore.Services;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.UI;

namespace SmartStore.DevTools.Tests
{
    /// <summary>
    /// Renders App/Views/OverlayTest/Page.cshtml, which has the widget zones "content_before" (with one widget) and
    /// "body_end_html_tag_before" and runs a child action, on a host with the plugin's registrations and its two overlay filters.
    /// The customer is a guest, or an admin when the request has the header X-Test-Customer: admin.
    /// </summary>
    [TestFixture]
    public class OverlayTests
    {
        private const string MachineName = "TEST-MACHINE";

        private readonly ProfilerSettings _settings = new ProfilerSettings();
        private readonly Mock<IDisplayControl> _displayControl = new Mock<IDisplayControl>();
        private WebApplication _app;
        private TestServer _server;

        [OneTimeSetUp]
        public async Task StartHost()
        {
            // The plugin registers its filters only for an installed shop.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";

            var env = new Mock<IApplicationEnvironment>();
            env.SetupGet(x => x.EnvironmentIdentifier).Returns(MachineName);

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "App"),
                // Runtime compilation takes its references from the application's dependency context.
                ApplicationName = typeof(OverlayTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer();
            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory(container =>
            {
                // SmartStore.Web's selector, which the plugin decorates.
                container.RegisterType<ProviderWidgetSelector>().As<IWidgetSelector>().InstancePerLifetimeScope();
                new DependencyRegistrar().Register(container, null, true);

                container.Register(c =>
                {
                    var request = c.Resolve<IHttpContextAccessor>().HttpContext.Request;
                    var customer = new Customer();
                    if (request.Headers["X-Test-Customer"] == "admin")
                    {
                        customer.CustomerRoleMappings.Add(new CustomerRoleMapping
                        {
                            CustomerRole = new CustomerRole { SystemName = SystemCustomerRoleNames.Administrators, Active = true }
                        });
                    }

                    var workContext = new Mock<IWorkContext>();
                    workContext.SetupGet(x => x.CurrentCustomer).Returns(customer);

                    var services = new Mock<ICommonServices>();
                    services.SetupGet(x => x.WorkContext).Returns(workContext.Object);
                    services.SetupGet(x => x.ApplicationEnvironment).Returns(env.Object);
                    return services.Object;
                }).As<ICommonServices>().InstancePerLifetimeScope();
            }));

            var s = builder.Services;
            s.AddHttpContextAccessor();
            s.AddMemoryCache();
            s.AddSingleton(env.Object);
            s.AddSingleton(_settings);
            s.AddSingleton(_displayControl.Object);
            s.AddScoped<IWidgetProvider, WidgetProvider>();
            s.AddTransient<IPostConfigureOptions<MvcOptions>, ChildActionMvcOptionsSetup>();

#pragma warning disable ASPDEPR003 // Runtime compilation, as plugin views use it.
            s.AddControllersWithViews(o =>
                {
                    // The plugin registers them for every SmartController (AsActionFilterFor); the test controller is a plain one.
                    o.Filters.Add(new ServiceFilterAttribute(typeof(WidgetZoneFilter)));
                    o.Filters.Add(new ServiceFilterAttribute(typeof(MachineNameFilter)));
                })
                .AddApplicationPart(typeof(OverlayTests).Assembly)
                .AddApplicationPart(typeof(WidgetsByZoneViewComponent).Assembly)
                .AddRazorRuntimeCompilation();
#pragma warning restore ASPDEPR003

            _app = builder.Build();
            _app.MapControllerRoute("default", "{controller}/{action}");
            await _app.StartAsync();
            _server = _app.GetTestServer();
        }

        [OneTimeTearDown]
        public async Task StopHost()
        {
            if (_app != null)
            {
                await _app.DisposeAsync();
            }

            DataSettings.Reload();
        }

        [SetUp]
        public void Reset()
        {
            _settings.DisplayWidgetZones = true;
            _settings.DisplayMachineName = true;
            _displayControl.Invocations.Clear();
        }

        /// <summary>
        /// Requests the page from loopback with the forwarded headers an orb portal or a local reverse proxy sends (and no X-Forwarded-For),
        /// so that a gate on the client being local would let the visitor through.
        /// </summary>
        private async Task<string> GetPageAsync(bool admin)
        {
            var context = await _server.SendAsync(c =>
            {
                c.Request.Method = "GET";
                c.Request.Path = "/OverlayTest/Page";
                c.Request.Host = new HostString("shop.onamp.dev");
                c.Request.Headers["X-Forwarded-Host"] = "shop.onamp.dev";
                c.Request.Headers["X-Forwarded-Proto"] = "https";
                c.Connection.RemoteIpAddress = IPAddress.Loopback;
                c.Connection.LocalIpAddress = IPAddress.Loopback;
                if (admin)
                {
                    c.Request.Headers["X-Test-Customer"] = "admin";
                }
            });

            var html = await new System.IO.StreamReader(context.Response.Body).ReadToEndAsync();
            Assert.That(context.Response.StatusCode, Is.EqualTo(200), html);
            Assert.That(html, Does.Contain("<child><p class=\"child\">child action</p>"), html);
            return html;
        }

        private static int Count(string html, string pattern) => Regex.Matches(html, pattern).Count;

        [Test]
        public async Task Guest_from_loopback_sees_no_overlay()
        {
            var html = await GetPageAsync(admin: false);

            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Not.Contain("widget-zone-info"));
                Assert.That(html, Does.Not.Contain("devtools-machinename"));
                Assert.That(html, Does.Not.Contain(MachineName));
                Assert.That(html, Does.Contain("<main><b>real widget</b></main>"));
            });
        }

        [Test]
        public async Task Admin_sees_the_zone_names_in_place_of_the_zone_widgets()
        {
            _settings.DisplayMachineName = false;

            var html = await GetPageAsync(admin: true);

            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Match(@"<main>\s*<span class=""badge[^""]*widget-zone-info"" title=""Widget Zone: content_before"">\s*content_before\s*</span>\s*</main>"));
                Assert.That(html, Does.Match(@"<end>\s*<span [^>]*widget-zone-info[^>]*>\s*body_end_html_tag_before\s*</span>\s*</end>"));
                Assert.That(html, Does.Not.Contain("real widget"));
                Assert.That(html, Does.Not.Contain("devtools-machinename"));
            });
        }

        [Test]
        public async Task Admin_sees_the_machine_name_once_before_the_body_end()
        {
            _settings.DisplayWidgetZones = false;

            var html = await GetPageAsync(admin: true);

            Assert.Multiple(() =>
            {
                // Once, although the child action's result goes through the filter too.
                Assert.That(Count(html, "class=\"devtools-machinename\""), Is.EqualTo(1), html);
                Assert.That(html, Does.Match($@"<end>\s*<style>[\s\S]*<div class=""devtools-machinename"">{MachineName}</div>\s*</end>"));
                Assert.That(html, Does.Contain("<main><b>real widget</b></main>"));
                Assert.That(html, Does.Not.Contain("widget-zone-info"));
            });
        }

        [Test]
        public async Task Admin_with_both_overlays_sees_the_zone_name_and_the_machine_name()
        {
            var html = await GetPageAsync(admin: true);

            Assert.That(html, Does.Match($@"<end>\s*<span [^>]*widget-zone-info[^>]*>\s*body_end_html_tag_before\s*</span>[\s\S]*<div class=""devtools-machinename"">{MachineName}</div>\s*</end>"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Displaying_widget_zones_keeps_the_page_out_of_the_output_cache(bool displayWidgetZones)
        {
            _settings.DisplayWidgetZones = displayWidgetZones;

            await GetPageAsync(admin: false);

            // Once per request: the child action does not mark it again.
            _displayControl.Verify(x => x.MarkRequestAsUncacheable(), displayWidgetZones ? Times.Once() : Times.Never());
        }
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

    public class OverlayTestController : Controller
    {
        private readonly IWidgetProvider _widgetProvider;

        public OverlayTestController(IWidgetProvider widgetProvider)
        {
            _widgetProvider = widgetProvider;
        }

        public IActionResult Page()
        {
            _widgetProvider.RegisterAction("content_before", "RealWidget", "OverlayTest", new { });
            return View();
        }

        public IActionResult RealWidget() => Content("<b>real widget</b>", "text/html");

        public IActionResult Child() => PartialView();
    }
}
