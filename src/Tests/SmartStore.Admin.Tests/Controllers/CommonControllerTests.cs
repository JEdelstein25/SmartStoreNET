using System;
using System.Net.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Directory;
using SmartStore.Data.Caching;
using SmartStore.Services;
using SmartStore.Services.Common;
using SmartStore.Services.Customers;
using SmartStore.Services.DataExchange.Import;
using SmartStore.Services.Directory;
using SmartStore.Services.Helpers;
using SmartStore.Services.Localization;
using SmartStore.Services.Media.Imaging;
using SmartStore.Services.Payments;
using SmartStore.Services.Shipping;
using SmartStore.Services.Tasks;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Admin.Tests.Controllers
{
    [TestFixture]
    public class CommonControllerTests
    {
        [Test]
        public void SetGridState_saves_the_state_the_grid_restores_on_the_next_visit()
        {
            var controller = CreateController();
            controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

            var state = new GridStateInfo.GridState { Page = 3, Size = 25, OrderBy = "Name-desc", Filter = "Name~contains~box" };
            controller.SetGridState("quantity-unit-grid", state, "/admin/quantityunit/list");

            // GridRenderer reads it back with GridStateInfo.Load; a TempData object instead of JSON would come back null.
            var restored = GridStateInfo.Load(controller.TempData, "quantity-unit-grid");

            Assert.That(restored, Is.Not.Null);
            Assert.That(restored.Path, Is.EqualTo("/admin/quantityunit/list"));
            Assert.That(restored.State.Page, Is.EqualTo(3));
            Assert.That(restored.State.Size, Is.EqualTo(25));
            Assert.That(restored.State.OrderBy, Is.EqualTo("Name-desc"));
            Assert.That(restored.State.Filter, Is.EqualTo("Name~contains~box"));
            Assert.That(GridStateInfo.Load(controller.TempData, "other-grid"), Is.Null);
        }

        private static CommonController CreateController()
        {
            return new CommonController(
                Lazy<IPaymentService>(),
                Lazy<IShippingService>(),
                Lazy<ICurrencyService>(),
                Lazy<IMeasureService>(),
                Mock.Of<ICustomerService>(),
                new Lazy<CommonSettings>(() => new CommonSettings()),
                new Lazy<CurrencySettings>(() => new CurrencySettings()),
                new Lazy<MeasureSettings>(() => new MeasureSettings()),
                Lazy<IDateTimeHelper>(),
                Mock.Of<ILanguageService>(),
                Mock.Of<ILocalizationService>(),
                Lazy<IImageCache>(),
                Lazy<IImportProfileService>(),
                Lazy<IIconExplorer>(),
                Mock.Of<IGenericAttributeService>(),
                Mock.Of<IDbCache>(),
                Mock.Of<ITaskScheduler>(),
                Mock.Of<ICommonServices>(),
                Mock.Of<IHttpClientFactory>(),
                Mock.Of<IWebHostEnvironment>());
        }

        private static Lazy<T> Lazy<T>() where T : class => new Lazy<T>(() => Mock.Of<T>());
    }
}
