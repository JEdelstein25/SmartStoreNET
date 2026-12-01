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
using SmartStore.Admin.Models.Orders;
using SmartStore.Core;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Payments;
using SmartStore.Core.Domain.Shipping;
using SmartStore.Core.Domain.Tax;
using SmartStore.Core.Events;
using SmartStore.Core.Logging;
using SmartStore.Core.Search;
using SmartStore.Services;
using SmartStore.Services.Affiliates;
using SmartStore.Services.Catalog;
using SmartStore.Services.Common;
using SmartStore.Services.Customers;
using SmartStore.Services.Directory;
using SmartStore.Services.Helpers;
using SmartStore.Services.Localization;
using SmartStore.Services.Media;
using SmartStore.Services.Orders;
using SmartStore.Services.Payments;
using SmartStore.Services.Pdf;
using SmartStore.Services.Search;
using SmartStore.Services.Security;
using SmartStore.Services.Shipping;
using SmartStore.Services.Stores;
using SmartStore.Services.Tax;
using SmartStore.Web.Framework.Modelling;
using SmartStore.Web.Framework.Plugins;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Admin.Tests.Controllers
{
    [TestFixture]
    public class OrderControllerTests
    {
        [Test]
        public async Task List_returns_only_orders_with_the_selected_order_statuses()
        {
            var orders = new List<Order>
            {
                CreateOrder(1, OrderStatus.Pending),
                CreateOrder(2, OrderStatus.Processing),
                CreateOrder(3, OrderStatus.Complete),
                CreateOrder(4, OrderStatus.Cancelled)
            };

            // The service filters by the status ids it gets, as the real query does.
            int[] requestedStatusIds = null;
            var orderService = new Mock<IOrderService>();
            orderService
                .Setup(x => x.SearchOrders(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(),
                    It.IsAny<int[]>(), It.IsAny<int[]>(), It.IsAny<int[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                    It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string[]>()))
                .Returns((int storeId, int customerId, DateTime? start, DateTime? end, int[] orderStatusIds, int[] paymentStatusIds, int[] shippingStatusIds,
                    string email, string guid, string number, int pageIndex, int pageSize, string billingName, string[] paymentMethods) =>
                {
                    requestedStatusIds = orderStatusIds;
                    var matches = orders.Where(o => orderStatusIds == null || orderStatusIds.Length == 0 || orderStatusIds.Contains(o.OrderStatusId));
                    return new PagedList<Order>(matches, pageIndex, pageSize);
                });

            var controller = CreateController(orderService.Object);

            var result = controller.OrderList(
                new GridCommand { Page = 1, PageSize = 10 },
                new OrderListModel { OrderStatusIds = "20,40" });

            var json = await Serialize(result);
            var rows = (JArray)json["data"];

            Assert.That(requestedStatusIds, Is.EquivalentTo(new[] { 20, 40 }));
            Assert.That(rows.Select(x => (int)x["Id"]), Is.EqualTo(new[] { 2, 4 }));
            Assert.That(rows.Select(x => (string)x["OrderStatus"]), Is.EqualTo(new[]
            {
                "Enums.SmartStore.Core.Domain.Orders.OrderStatus.Processing",
                "Enums.SmartStore.Core.Domain.Orders.OrderStatus.Cancelled"
            }));
            Assert.That((int)json["total"], Is.EqualTo(2));
        }

        private static Order CreateOrder(int id, OrderStatus status)
        {
            return new Order
            {
                Id = id,
                OrderStatus = status,
                PaymentStatus = PaymentStatus.Pending,
                ShippingStatus = ShippingStatus.ShippingNotRequired,
                BillingAddress = new Address { FirstName = "First" + id, LastName = "Last" + id, Email = $"c{id}@example.com" },
                CreatedOnUtc = new DateTime(2026, 11, id, 0, 0, 0, DateTimeKind.Utc)
            };
        }

        private static OrderController CreateController(IOrderService orderService)
        {
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingLanguage).Returns(new Language { Id = 1 });

            // Enum texts come back as their resource keys.
            var localization = new Mock<ILocalizationService>();
            localization
                .Setup(x => x.GetResource(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((string key, int languageId, bool logIfNotFound, string defaultValue, bool returnEmptyIfNotFound) => key);

            var orderReportService = new Mock<IOrderReportService>();
            orderReportService
                .Setup(x => x.GetOrderAverageReportLine(It.IsAny<IQueryable<Order>>()))
                .Returns(new OrderAverageReportLine());

            var services = new Mock<ICommonServices>();
            services.SetupGet(x => x.StoreService).Returns(Mock.Of<IStoreService>());

            var controller = new OrderController(
                orderService,
                orderReportService.Object,
                Mock.Of<IOrderProcessingService>(),
                Mock.Of<IDateTimeHelper>(),
                Mock.Of<IPriceFormatter>(),
                localization.Object,
                workContext.Object,
                Mock.Of<ICurrencyService>(),
                Mock.Of<IEncryptionService>(),
                Mock.Of<IPaymentService>(),
                Mock.Of<IMeasureService>(),
                Mock.Of<IAddressService>(),
                Mock.Of<ICountryService>(),
                Mock.Of<IStateProvinceService>(),
                Mock.Of<IProductService>(),
                Mock.Of<ICategoryService>(),
                Mock.Of<IManufacturerService>(),
                Mock.Of<IProductAttributeService>(),
                Mock.Of<IProductAttributeParser>(),
                Mock.Of<IProductAttributeFormatter>(),
                Mock.Of<IShoppingCartService>(),
                Mock.Of<IGiftCardService>(),
                Mock.Of<IDownloadService>(),
                Mock.Of<IShipmentService>(),
                Mock.Of<ITaxService>(),
                Mock.Of<IPriceCalculationService>(),
                Mock.Of<IEventPublisher>(),
                Mock.Of<ICustomerService>(),
                null,
                Mock.Of<IAffiliateService>(),
                Mock.Of<ICustomerActivityService>(),
                Mock.Of<ICatalogSearchService>(),
                Mock.Of<IPdfConverter>(),
                new CatalogSettings(),
                new TaxSettings(),
                new MeasureSettings(),
                new PdfSettings(),
                new AddressSettings(),
                new AdminAreaSettings(),
                new SearchSettings(),
                new ShoppingCartSettings(),
                new Lazy<MediaSettings>(() => new MediaSettings()),
                Mock.Of<IMediaService>());

            controller.Services = services.Object;
            return controller;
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
