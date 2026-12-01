using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.Services.Cms;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Theming;

namespace SmartStore.Web.Framework.Tests.Filters
{
    public class NotifyTestController : SmartController
    {
        public IActionResult Add(string message)
        {
            NotifySuccess(message);
            return Content("added");
        }

        public IActionResult Delete(string message)
        {
            NotifySuccess(message);
            return RedirectToAction("Page");
        }

        /// <summary>Lists the notifications as the page layout's notification partial reads them.</summary>
        public IActionResult Show()
        {
            return Content(string.Join("|", ResolveNotifications(CreateViewContext())));
        }

        /// <summary>A page whose layout runs a child action (such as the admin navbar) before it reads the notifications.</summary>
        public async Task<IActionResult> Page()
        {
            var viewContext = CreateViewContext();
            var navbar = await viewContext.InvokeChildActionAsync("Navbar");
            using var writer = new StringWriter();
            navbar.WriteTo(writer, System.Text.Encodings.Web.HtmlEncoder.Default);
            return Content(writer + ":" + string.Join("|", ResolveNotifications(viewContext)));
        }

        public IActionResult Navbar()
        {
            return Content("navbar");
        }

        private ViewContext CreateViewContext()
        {
            return new ViewContext(ControllerContext, new Mock<IView>().Object, ViewData, TempData, TextWriter.Null, new HtmlHelperOptions());
        }

        private static IEnumerable<string> ResolveNotifications(ViewContext viewContext)
        {
            var helper = new WebViewPageHelper();
            helper.Initialize(viewContext);
            return helper.ResolveNotifications(NotifyType.Success).Select(x => x.Text);
        }
    }

    [TestFixture]
    public class NotifyAttributeTests
    {
        private WebApplication _app;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            // An installed shop: otherwise the framework redirects every request to the installer.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string> { ["sm:EnableDynamicDiscovery"] = "false" });
            // Cookie TempData, as SmartStore.Web uses it (the default of AddControllersWithViews).
            builder.Services.AddControllersWithViews().AddApplicationPart(typeof(NotifyAttributeTests).Assembly);
            builder.Services.AddScoped(_ => new Mock<IProviderManager>().Object);
            builder.Host.UseSmartStoreEngine();

            _app = builder.Build();

            // The framework's filters read the work context, store and settings, which need the database; fixed ones stand in.
            _app.Use((context, next) =>
            {
                var workContext = new Mock<IWorkContext>();
                workContext.SetupGet(x => x.WorkingLanguage).Returns(new Language { Id = 1, LanguageCulture = "en-US", UniqueSeoCode = "en" });
                workContext.SetupGet(x => x.CurrentCustomer).Returns(new Customer());
                var storeContext = new Mock<IStoreContext>();
                storeContext.SetupGet(x => x.CurrentStore).Returns(new Store { Id = 1 });

                var scope = context.RequestServices.GetRequiredService<ILifetimeScope>().BeginLifetimeScope(b =>
                {
                    b.RegisterInstance(workContext.Object);
                    b.RegisterInstance(storeContext.Object);
                    b.RegisterInstance(new SeoSettings());
                    b.RegisterInstance(new Mock<IMenuStorage>().Object);
                    b.RegisterInstance(new DbQuerySettings(true, true));
                });
                context.Response.RegisterForDispose(scope);
                context.RequestServices = new AutofacServiceProvider(scope);
                return next(context);
            });
            _app.MapControllerRoute("default", "{controller}/{action}");
            await _app.StartAsync();
        }

        [OneTimeTearDown]
        public async Task TearDown()
        {
            await _app.DisposeAsync();
            DataSettings.Reload();
        }

        /// <summary>A browser: sends the cookies the earlier responses set.</summary>
        private class Browser
        {
            private readonly HttpClient _client;
            private readonly Dictionary<string, string> _cookies = new();

            public Browser(HttpClient client)
            {
                _client = client;
            }

            public IReadOnlyDictionary<string, string> Cookies => _cookies;

            public async Task<HttpResponseMessage> Send(string url, HttpStatusCode expectedStatus = HttpStatusCode.OK)
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                if (_cookies.Count > 0)
                    request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(x => x.Key + "=" + x.Value)));

                var response = await _client.SendAsync(request);
                Assert.That(response.StatusCode, Is.EqualTo(expectedStatus), url + ": " + await response.Content.ReadAsStringAsync());

                foreach (var header in response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [])
                {
                    var pair = header.Split(';')[0].Split('=', 2);
                    if (pair[1].Length == 0)
                        _cookies.Remove(pair[0]);
                    else
                        _cookies[pair[0]] = pair[1];
                }

                return response;
            }

            public async Task<string> Get(string url)
            {
                return await (await Send(url)).Content.ReadAsStringAsync();
            }
        }

        [Test]
        public async Task Durable_notification_survives_cookie_tempdata_and_stays_deduplicated()
        {
            var browser = new Browser(_app.GetTestClient());

            await browser.Get("/NotifyTest/Add?message=Saved");
            Assert.That(browser.Cookies, Is.Not.Empty, "TempData cookie written");

            // The same message again, before any page showed it, plus another one.
            await browser.Get("/NotifyTest/Add?message=Saved");
            await browser.Get("/NotifyTest/Add?message=Other");

            Assert.That(await browser.Get("/NotifyTest/Show"), Is.EqualTo("Saved|Other"));
            Assert.That(await browser.Get("/NotifyTest/Show"), Is.Empty, "shown once, then gone");
        }

        [Test]
        public async Task Notification_before_a_redirect_shows_on_the_redirected_page_only()
        {
            var browser = new Browser(_app.GetTestClient());

            var redirect = await browser.Send("/NotifyTest/Delete?message=Deleted", HttpStatusCode.Redirect);
            var page = redirect.Headers.Location.OriginalString;

            Assert.That(await browser.Get(page), Is.EqualTo("navbar:Deleted"), "the redirected page shows it");
            Assert.That(await browser.Get(page), Is.EqualTo("navbar:"), "the next page does not");
            Assert.That(browser.Cookies, Is.Empty, "TempData cookie removed");
        }
    }
}
