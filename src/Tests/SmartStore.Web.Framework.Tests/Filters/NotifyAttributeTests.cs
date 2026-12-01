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

        /// <summary>Lists the notifications as the page layout's notification partial reads them.</summary>
        public IActionResult Show()
        {
            var helper = new WebViewPageHelper();
            helper.Initialize(new ViewContext(ControllerContext, new Mock<IView>().Object, ViewData, TempData, TextWriter.Null, new HtmlHelperOptions()));
            return Content(string.Join("|", helper.ResolveNotifications(NotifyType.Success)));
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

        [Test]
        public async Task Durable_notification_survives_cookie_tempdata_and_stays_deduplicated()
        {
            var client = _app.GetTestClient();
            var cookies = new Dictionary<string, string>();

            async Task<string> Get(string url)
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                if (cookies.Count > 0)
                    request.Headers.Add("Cookie", string.Join("; ", cookies.Select(x => x.Key + "=" + x.Value)));

                var response = await client.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), url + ": " + body);

                foreach (var header in response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [])
                {
                    var pair = header.Split(';')[0].Split('=', 2);
                    if (pair[1].Length == 0)
                        cookies.Remove(pair[0]);
                    else
                        cookies[pair[0]] = pair[1];
                }

                return body;
            }

            await Get("/NotifyTest/Add?message=Saved");
            Assert.That(cookies, Is.Not.Empty, "TempData cookie written");

            // The same message again, before any page showed it, plus another one.
            await Get("/NotifyTest/Add?message=Saved");
            await Get("/NotifyTest/Add?message=Other");

            Assert.That(await Get("/NotifyTest/Show"), Is.EqualTo("Saved|Other"));
            Assert.That(await Get("/NotifyTest/Show"), Is.Empty, "shown once, then gone");
        }
    }
}
