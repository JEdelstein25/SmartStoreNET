using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Discounts;
using SmartStore.Core.Logging;
using SmartStore.Rules;
using SmartStore.Services.Catalog;
using SmartStore.Services.Discounts;
using SmartStore.Services.Helpers;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Admin.Tests.Controllers
{
    [TestFixture]
    public class DiscountControllerTests
    {
        [Test]
        public async Task AllDiscounts_returns_the_picker_choices_as_json()
        {
            // The discount picker on product, category and manufacturer edit pages loads its list from this action.
            var discountService = new Mock<IDiscountService>();
            discountService
                .Setup(x => x.GetAllDiscounts(DiscountType.AssignedToSkus, null, true))
                .Returns(new List<Discount>
                {
                    new Discount { Id = 3, Name = "Summer sale", DiscountType = DiscountType.AssignedToSkus },
                    new Discount { Id = 5, Name = "Clearance", DiscountType = DiscountType.AssignedToSkus }
                });

            var controller = new DiscountController(
                discountService.Object,
                Mock.Of<ICategoryService>(),
                Mock.Of<IManufacturerService>(),
                Mock.Of<IProductService>(),
                Mock.Of<IDateTimeHelper>(),
                Mock.Of<ICustomerActivityService>(),
                Mock.Of<IRuleStorage>(),
                Mock.Of<IPriceFormatter>(),
                new AdminAreaSettings());

            var result = controller.AllDiscounts("None", "5", DiscountType.AssignedToSkus);

            Assert.That(result, Is.TypeOf<JsonResult>());

            var httpContext = new DefaultHttpContext();
            httpContext.Response.Body = new MemoryStream();
            var jsonNet = new JsonNetResult(Mock.Of<IDateTimeHelper>()) { Data = ((JsonResult)result).Value };
            await jsonNet.ExecuteResultAsync(new ActionContext(httpContext, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()));
            httpContext.Response.Body.Position = 0;
            var json = JArray.Parse(await new StreamReader(httpContext.Response.Body).ReadToEndAsync());

            Assert.That(json, Has.Count.EqualTo(3));
            Assert.That((string)json[0]["id"], Is.EqualTo("0"));
            Assert.That((string)json[0]["text"], Is.EqualTo("None"));
            Assert.That((string)json[1]["id"], Is.EqualTo("3"));
            Assert.That((bool)json[1]["selected"], Is.False);
            Assert.That((string)json[2]["id"], Is.EqualTo("5"));
            Assert.That((string)json[2]["text"], Is.EqualTo("Clearance"));
            Assert.That((bool)json[2]["selected"], Is.True);
        }
    }
}
