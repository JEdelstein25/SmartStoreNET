using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Security;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.IO;
using SmartStore.Core.Security;
using SmartStore.Services;
using SmartStore.Services.Common;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Filters;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Framework.Theming;
using SmartStore.Web.Framework.Tests.Theming;
using SmartStore.Web.Framework.Tests.UI;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.Filters
{
    /// <summary>
    /// Pages that render child actions of public and admin controllers (UI/App/Views/ChildFilterPage and ChildFilterHost):
    /// the filters that skipped child actions in MVC 5 run once per request, and a child does not get their redirects.
    /// </summary>
    [TestFixture]
    public class ChildActionPageTests
    {
        private WebApplication _app;
        private HttpClient _client;
        private string _rootPath;
        private Mock<ICustomerService> _customerService;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            // An installed shop: most of these filters do nothing otherwise.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";

            _rootPath = Path.Combine(Path.GetTempPath(), "sm-childfilters-" + Path.GetRandomFileName());
            Directory.CreateDirectory(Path.Combine(_rootPath, "App_Data"));

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "UI", "App"),
                ApplicationName = typeof(ChildActionPageTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer();

            var env = new Mock<IApplicationEnvironment>();
            env.SetupGet(x => x.AppDataFolder).Returns(new VirtualFolder("~/App_Data/", new TestVirtualPathProvider(_rootPath)));

            // Each read returns a customer whose last activity is old, so every run of CustomerLastActivityAttribute writes.
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.CurrentCustomer).Returns(() => new Customer { LastActivityDateUtc = DateTime.UtcNow.AddHours(-1) });
            var storeContext = new Mock<IStoreContext>();
            storeContext.SetupGet(x => x.CurrentStore).Returns(new Store { Id = 1 });
            var permissionService = new Mock<IPermissionService>();
            permissionService.Setup(x => x.Authorize(It.IsAny<string>())).Returns(true);
            var webHelper = new Mock<IWebHelper>();
            webHelper.Setup(x => x.GetCurrentIpAddress()).Returns("10.0.0.1");
            webHelper.Setup(x => x.GetStoreLocation()).Returns("http://localhost/");
            webHelper.Setup(x => x.GetThisPageUrl(It.IsAny<bool>())).Returns("http://localhost/childfilterhost/host");
            _customerService = new Mock<ICustomerService>();

            var services = builder.Services;
            services.AddHttpContextAccessor();
            services.AddMemoryCache();
            services.AddSingleton(env.Object);
            services.AddSingleton(workContext.Object);
            services.AddSingleton(storeContext.Object);
            services.AddSingleton(permissionService.Object);
            services.AddSingleton(webHelper.Object);
            services.AddSingleton(_customerService.Object);
            services.AddSingleton(new Mock<IUserAgent>().Object);
            services.AddSingleton(new Mock<ICommonServices>().Object);
            services.AddSingleton(new Mock<ICookieManager>().Object);
            services.AddSingleton(new SeoSettings { CanonicalHostNameRule = CanonicalHostNameRule.NoRule });
            services.AddSingleton(new SecuritySettings { AdminAreaAllowedIpAddresses = new() { "10.9.9.9" } });
            services.AddSingleton(new PrivacySettings { EnableCookieConsent = true, StoreLastIpAddress = false });
            services.AddSingleton(new CustomerSettings { StoreLastVisitedPage = false });
            // "?closed=1" closes the store.
            services.AddScoped(sp => new StoreInformationSettings { StoreClosed = sp.GetRequiredService<IHttpContextAccessor>().HttpContext.Request.Query.ContainsKey("closed") });
            services.AddScoped<IWidgetProvider, WidgetProvider>();
            services.AddScoped<IWidgetSelector, ProviderWidgetSelector>();
            services.AddScoped<CookieConsentFilter>();
            services.AddTransient<IPostConfigureOptions<MvcOptions>, ChildActionMvcOptionsSetup>();
            // As AddSmartStoreTheming: admin views (UI/App/Administration) are found only for admin themed results.
            services.Configure<RazorViewEngineOptions>(o => o.ViewLocationExpanders.Add(new ThemeViewLocationExpander(new[] { "~/Plugins/" }, false)));
            // As SmartMvcOptionsSetup adds it.
            services.Configure<MvcOptions>(o => o.Conventions.Add(new ControllerFilterConvention().Add<PublicControllerBase, CookieConsentFilter>()));

#pragma warning disable ASPDEPR003 // Runtime compilation, as theme and plugin views use it (AddSmartStoreTheming).
            services.AddControllersWithViews()
                .AddApplicationPart(typeof(ChildActionPageTests).Assembly)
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
            DataSettings.Reload();
        }

        private async Task<(HttpResponseMessage Response, string Html)> Get(string path)
        {
            var response = await _client.GetAsync(path);
            return (response, await response.Content.ReadAsStringAsync());
        }

        [Test]
        public async Task Page_with_several_child_actions_updates_last_activity_and_registers_cookie_consent_once()
        {
            _customerService.Invocations.Clear();

            // Lowercase, so that RewriteUrlAttribute does not redirect the page.
            var (response, html) = await Get("/childfilterpage/index");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            Assert.That(html, Does.Contain("<box>1</box><box>2</box><box>3</box>"));
            Assert.That(Regex.Matches(html, "<cookie-manager>").Count, Is.EqualTo(1), html);
            _customerService.Verify(x => x.UpdateCustomer(It.IsAny<Customer>()), Times.Once);
        }

        [Test]
        public async Task Child_action_of_a_closed_store_renders()
        {
            var (response, html) = await Get("/childfilterhost/host?child=ChildFilterWidget&closed=1");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            Assert.That(html, Does.Contain("<host><box>7</box></host>"));
        }

        [Test]
        public async Task Child_action_with_a_blocked_ip_address_renders()
        {
            var (response, html) = await Get("/childfilterhost/host?child=ChildFilterAdminWidget");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            Assert.That(html, Does.Contain("<host><admin-box></admin-box></host>"));
        }

        [Test]
        public async Task RedirectToConfiguration_in_a_child_action_redirects_the_response()
        {
            var (response, html) = await Get("/childfilterhost/host?child=ChildFilterConfigure");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), html);
            Assert.That(response.Headers.Location?.ToString(), Is.EqualTo("/Admin/Plugin/ConfigurePlugin?systemName=Test.Plugin"));
        }

        [Test]
        public async Task Redirect_of_a_child_action_ends_the_page_and_skips_later_child_actions()
        {
            ChildFilterFailingController.Runs = 0;

            // As a plugin's Configure save in the admin layout, whose Navbar child action failed after the redirect.
            var (response, html) = await Get("/childfilterhost/redirectingpage");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), html);
            Assert.That(response.Headers.Location?.ToString(), Is.EqualTo("/Admin/Plugin/ConfigurePlugin?systemName=Test.Plugin"));
            Assert.That(html, Is.Empty);
            Assert.That(ChildFilterFailingController.Runs, Is.EqualTo(0));
        }

        [Test]
        public async Task Admin_child_action_finds_its_admin_view_on_a_not_found_page()
        {
            // As the theme preview tool on a storefront 404.
            var (response, html) = await Get("/childfilterhost/notfoundpage");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), html);
            Assert.That(html, Is.EqualTo("<not-found><preview-tool></preview-tool></not-found>"));
        }
    }

    /// <summary>An admin child action whose view is only in the admin views, as the theme preview tool.</summary>
    [Area("Admin"), AdminThemed]
    public class ChildFilterPreviewController : Controller
    {
        public IActionResult Tool() => PartialView();
    }

    /// <summary>A child action that fails, as one that renders an admin view after the response turned into a redirect.</summary>
    public class ChildFilterFailingController : Controller
    {
        public static int Runs;

        public IActionResult Box()
        {
            Runs++;
            throw new InvalidOperationException("The child action ran after a redirect.");
        }
    }

    public class ChildFilterPageController : PublicControllerBase
    {
        public IActionResult Index() => View();
    }

    public class ChildFilterWidgetController : PublicControllerBase
    {
        public IActionResult Box(int n = 7) => Content($"<box>{n}</box>", "text/html");
    }

    [AdminValidateIpAddress]
    public class ChildFilterAdminWidgetController : Controller
    {
        public IActionResult Box() => Content("<admin-box></admin-box>", "text/html");
    }

    public class ChildFilterConfigureController : SmartController
    {
        public IActionResult Box() => RedirectToConfiguration("Test.Plugin");
    }

    [Area("Admin")]
    public class PluginController : Controller
    {
        public IActionResult ConfigurePlugin(string systemName) => Content(systemName);
    }

    /// <summary>The cookie consent widget that <see cref="CookieConsentFilter"/> registers.</summary>
    public class CommonController : Controller
    {
        public IActionResult CookieManager() => Content("<cookie-manager></cookie-manager>", "text/html");
    }

    /// <summary>A page that is not a public or admin controller and renders the child action <c>?child=</c> names.</summary>
    public class ChildFilterHostController : Controller
    {
        public IActionResult Host(string child)
        {
            ViewBag.Child = child;
            return View();
        }

        /// <summary>Renders a child action that redirects, then one that fails.</summary>
        public IActionResult RedirectingPage() => View();

        /// <summary>A not found page, as HandleExceptionFilter renders it, with an admin child action.</summary>
        public IActionResult NotFoundPage()
        {
            var result = View();
            result.StatusCode = 404;
            return result;
        }
    }
}
