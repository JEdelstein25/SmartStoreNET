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
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Infrastructure;
using SmartStore.Services.Directory;
using SmartStore.Services.Helpers;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.Modelling;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Admin.Tests.Controllers
{
    [TestFixture]
    public class QuantityUnitControllerTests
    {
        private IEngine _previousEngine;

        [SetUp]
        public void SetUp()
        {
            // ToModel() maps through MapperFactory, which looks up custom mappers with the engine's type finder.
            _previousEngine = Singleton<IEngine>.Instance;
            var engine = new Mock<IEngine>();
            engine.Setup(x => x.Resolve<ITypeFinder>(It.IsAny<string>())).Returns(NullTypeFinder.Instance);
            EngineContext.Replace(engine.Object);
        }

        [TearDown]
        public void TearDown()
        {
            EngineContext.Replace(_previousEngine);
        }

        [Test]
        public async Task List_returns_the_requested_page_and_the_total_as_grid_json()
        {
            var service = new Mock<IQuantityUnitService>();
            service.Setup(x => x.GetAllQuantityUnits()).Returns(new List<QuantityUnit>
            {
                new QuantityUnit { Id = 7, Name = "Piece", NamePlural = "Pieces", DisplayOrder = 1 },
                new QuantityUnit { Id = 3, Name = "Box", NamePlural = "Boxes", DisplayOrder = 2 },
                new QuantityUnit { Id = 5, Name = "Pallet", NamePlural = "Pallets", DisplayOrder = 3, IsDefault = true }
            });

            var controller = new QuantityUnitController(service.Object, Mock.Of<ILocalizedEntityService>(), Mock.Of<ILanguageService>());

            var result = controller.List(new GridCommand { Page = 2, PageSize = 2 });

            var json = await Serialize(result);

            Assert.That((int)json["total"], Is.EqualTo(3));
            Assert.That(json["data"], Has.Count.EqualTo(1));
            Assert.That((int)json["data"][0]["Id"], Is.EqualTo(5));
            Assert.That((string)json["data"][0]["Name"], Is.EqualTo("Pallet"));
            Assert.That((bool)json["data"][0]["IsDefault"], Is.True);
        }

        /// <summary>
        /// Writes the action's JsonResult as SmartController's JsonNet filter does in a request.
        /// </summary>
        private static async Task<JObject> Serialize(ActionResult result)
        {
            Assert.That(result, Is.TypeOf<JsonResult>());

            var httpContext = new DefaultHttpContext();
            httpContext.Response.Body = new MemoryStream();

            var jsonNet = new JsonNetResult(Mock.Of<IDateTimeHelper>()) { Data = ((JsonResult)result).Value };
            await jsonNet.ExecuteResultAsync(new ActionContext(httpContext, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()));

            httpContext.Response.Body.Position = 0;
            return JObject.Parse(await new StreamReader(httpContext.Response.Body).ReadToEndAsync());
        }
    }
}
