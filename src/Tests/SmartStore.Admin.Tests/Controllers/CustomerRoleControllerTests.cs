using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Core;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Logging;
using SmartStore.Rules;
using SmartStore.Services.Customers;
using SmartStore.Services.Helpers;
using SmartStore.Services.Tasks;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Admin.Tests.Controllers
{
    [TestFixture]
    public class CustomerRoleControllerTests
    {
        [Test]
        public async Task AllCustomerRoles_returns_the_role_picker_choices_as_json()
        {
            var roles = new List<CustomerRole>
            {
                new CustomerRole { Id = 1, Name = "Registered", IsSystemRole = true },
                new CustomerRole { Id = 2, Name = "Wholesale" },
                new CustomerRole { Id = 3, Name = "Gold" }
            };

            var customerService = new Mock<ICustomerService>();
            customerService
                .Setup(x => x.GetAllCustomerRoles(true, It.IsAny<int>(), It.IsAny<int>()))
                .Returns(new PagedList<CustomerRole>(roles, 0, int.MaxValue));

            var controller = new CustomerRoleController(
                customerService.Object,
                Mock.Of<ICustomerActivityService>(),
                Mock.Of<IRuleStorage>(),
                new Lazy<ITaskScheduler>(() => Mock.Of<ITaskScheduler>()),
                new Lazy<IScheduleTaskService>(() => Mock.Of<IScheduleTaskService>()),
                new CustomerSettings(),
                new AdminAreaSettings());

            // What the product Edit page's role picker requests: no system roles, role 2 selected.
            var result = controller.AllCustomerRoles(null, "2", false);

            var json = await Serialize(result);

            Assert.That(json.Select(x => (string)x["text"]), Is.EqualTo(new[] { "Gold", "Wholesale" }));
            Assert.That(json.Select(x => (string)x["id"]), Is.EqualTo(new[] { "3", "2" }));
            Assert.That(json.Select(x => (bool)x["selected"]), Is.EqualTo(new[] { false, true }));
        }

        /// <summary>
        /// Writes the action's JsonResult as SmartController's JsonNet filter does in a request.
        /// </summary>
        private static async Task<JArray> Serialize(ActionResult result)
        {
            Assert.That(result, Is.TypeOf<JsonResult>());

            var httpContext = new DefaultHttpContext();
            httpContext.Response.Body = new MemoryStream();

            var jsonNet = new JsonNetResult(Mock.Of<IDateTimeHelper>()) { Data = ((JsonResult)result).Value };
            await jsonNet.ExecuteResultAsync(new ActionContext(httpContext, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()));

            httpContext.Response.Body.Position = 0;
            return JArray.Parse(await new StreamReader(httpContext.Response.Body).ReadToEndAsync());
        }
    }
}
