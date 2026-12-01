using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Seo;
using SmartStore.Services.Seo;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Routing;
using SmartStore.Web.Framework.Seo;

namespace SmartStore.Web.Framework.Tests.Routing
{
    public class RoutingTestProductController : Controller
    {
        // Echoes the action, the id the slug resolved to, and links generated inside the request.
        public IActionResult ProductDetails(int productid, [FromServices] LinkGenerator links)
        {
            var product = links.GetPathByRouteValues(HttpContext, "Product", new { SeName = "other-product" });
            var cart = links.GetPathByRouteValues(HttpContext, "Cart", new { });
            var media = links.GetPathByRouteValues(HttpContext, "Media", new { path = "a.png" });
            return Content($"ProductDetails {productid}|{product}|{cart}|{media}");
        }

        public IActionResult Cart([FromServices] LinkGenerator links)
        {
            return Content(links.GetPathByRouteValues(HttpContext, "Product", new { SeName = "other-product" }));
        }

        public IActionResult Media() => Content("media");
    }

    [TestFixture]
    public class LocalizedRoutingTests
    {
        private WebApplication _app;
        private HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            // DatabaseIsInstalled() caches its answer; an earlier fixture may have cached "not installed".
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore";
            LocalizedRoute.ClearSeoFriendlyUrlsCachedValue();

            GenericPathRoute.RegisterPaths(new GenericPath
            {
                EntityName = "Product",
                IdParamName = "productid",
                Controller = "RoutingTestProduct",
                Action = "ProductDetails"
            });

            var urlRecords = new Mock<IUrlRecordService>();
            urlRecords.Setup(x => x.GetBySlug("some-slug")).Returns(new UrlRecord { EntityName = "Product", EntityId = 42, IsActive = true, Slug = "some-slug" });
            urlRecords.Setup(x => x.GetBySlug("old-slug")).Returns(new UrlRecord { EntityName = "Product", EntityId = 42, IsActive = false, Slug = "old-slug" });
            urlRecords.Setup(x => x.GetActiveSlug(42, "Product", 0)).Returns("some-slug");

            var webHelper = new Mock<IWebHelper>();
            webHelper.Setup(x => x.GetStoreLocation()).Returns("http://localhost/");

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddControllers().AddApplicationPart(typeof(RoutingTestProductController).Assembly);
            builder.Services.AddSingleton(urlRecords.Object);
            builder.Services.AddSingleton(webHelper.Object);
            builder.Services.AddSingleton(new LocalizationSettings { SeoFriendlyUrlsForLanguagesEnabled = true });
            builder.Services.AddSmartRouting();

            _app = builder.Build();
            _app.UseRouting();
            _app.MapControllerRoute("Media", "media/{*path}", new { controller = "RoutingTestProduct", action = "Media" });
            _app.MapLocalizedRoute("Cart", "cart", new { controller = "RoutingTestProduct", action = "Cart" });
            _app.MapGenericPathUrls();
            _app.MapGenericPathRoute();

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
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), path);
            return await response.Content.ReadAsStringAsync();
        }

        [Test]
        public async Task Slug_with_and_without_seo_code_resolve_to_the_same_action()
        {
            var neutral = await Get("/some-slug");
            var localized = await Get("/en/some-slug");

            Assert.That(neutral, Does.StartWith("ProductDetails 42|"));
            Assert.That(localized, Does.StartWith("ProductDetails 42|"));
        }

        [Test]
        public async Task Named_routes_keep_the_seo_code_of_the_request()
        {
            // Generated in a /de/ request: the slug route and another localized route get /de/, a route without a culture does not.
            Assert.That(await Get("/de/some-slug"), Is.EqualTo("ProductDetails 42|/de/other-product|/de/cart|/media/a.png"));
            Assert.That(await Get("/some-slug"), Is.EqualTo("ProductDetails 42|/other-product|/cart|/media/a.png"));

            // Another controller action than the one the link points to.
            Assert.That(await Get("/de/cart"), Is.EqualTo("/de/other-product"));
            Assert.That(await Get("/cart"), Is.EqualTo("/other-product"));
        }

        [Test]
        public async Task Inactive_slug_redirects_permanently_to_the_active_one()
        {
            var response = await _client.GetAsync("/de/old-slug");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.MovedPermanently));
            Assert.That(response.Headers.Location?.ToString(), Is.EqualTo("http://localhost/de/some-slug"));
        }

        [Test]
        public async Task Path_that_is_no_seo_code_is_a_slug()
        {
            // "xyz" is no valid culture code, so "/xyz/some-slug" is the slug "xyz/some-slug", which does not exist.
            var response = await _client.GetAsync("/xyz/some-slug");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
    }
}
