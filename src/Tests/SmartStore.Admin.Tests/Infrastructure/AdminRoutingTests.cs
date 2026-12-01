using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using SmartStore.Admin.Infrastructure;

namespace SmartStore.Admin.Controllers
{
    // Stands in for the admin ProductController until #59 ports it: same namespace, so the same area convention applies.
    public class ProductController : Controller
    {
        public IActionResult Edit(int id)
        {
            var values = RouteData.Values;
            return Content($"{values["area"]}|{GetType().FullName}|{values["action"]}|{id}");
        }
    }
}

namespace SmartStore.Admin.Tests.Infrastructure
{
    // Outside SmartStore.Admin.Controllers: must not be reachable through the admin route.
    public class OrderController : Controller
    {
        public IActionResult Edit(int id) => Content("not admin");
    }

    [TestFixture]
    public class AdminRoutingTests
    {
        private WebApplication _app;
        private HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services
                .AddControllers(o => o.Conventions.Add(new AdminAreaConvention()))
                .AddApplicationPart(typeof(AdminRoutingTests).Assembly);

            _app = builder.Build();
            _app.UseRouting();
            new RouteProvider().RegisterRoutes(_app);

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
        public async Task Admin_route_maps_product_edit_to_ProductController_Edit_in_area_Admin()
        {
            var response = await _client.GetAsync("/admin/product/edit/5");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("Admin|SmartStore.Admin.Controllers.ProductController|Edit|5"));
        }

        [Test]
        public async Task Admin_route_does_not_match_controllers_outside_the_admin_namespace()
        {
            var response = await _client.GetAsync("/admin/order/edit/5");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
    }
}
