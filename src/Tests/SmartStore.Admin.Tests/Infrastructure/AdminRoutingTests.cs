using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Admin.Infrastructure;

namespace SmartStore.Admin.Tests.Infrastructure
{
    // Outside SmartStore.Admin.Controllers: must not be reachable through the admin route.
    public class NotAdminController : Controller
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
                .AddApplicationPart(typeof(ProductController).Assembly)
                .AddApplicationPart(typeof(AdminRoutingTests).Assembly);

            _app = builder.Build();
            _app.UseRouting();

            // Reports the action the route selected instead of running it, so the real controllers need none of their services.
            _app.Use(async (context, next) =>
            {
                var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
                if (action == null)
                {
                    await next(context);
                    return;
                }

                await context.Response.WriteAsync($"{context.GetRouteValue("area")}|{action.ControllerTypeInfo.FullName}|{action.ActionName}|{context.GetRouteValue("id")}");
            });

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
        public async Task Admin_route_maps_the_role_picker_list_to_CustomerRoleController_AllCustomerRoles()
        {
            // The URL the CustomerRoles editor template requests (product Edit, customer settings).
            var response = await _client.GetAsync("/admin/customerrole/allcustomerroles?selectedIds=2&includeSystemRoles=false");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("Admin|SmartStore.Admin.Controllers.CustomerRoleController|AllCustomerRoles|"));
        }

        [Test]
        public async Task Admin_route_does_not_match_controllers_outside_the_admin_namespace()
        {
            var response = await _client.GetAsync("/admin/notadmin/edit/5");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
    }
}
