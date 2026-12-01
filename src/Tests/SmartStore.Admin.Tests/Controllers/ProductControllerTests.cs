using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Autofac;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Moq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Admin.Models.Catalog;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Discounts;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Events;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Logging;
using SmartStore.Core.Search;
using SmartStore.Services;
using SmartStore.Services.Catalog;
using SmartStore.Services.Catalog.Modelling;
using SmartStore.Services.Common;
using SmartStore.Services.Customers;
using SmartStore.Services.Directory;
using SmartStore.Services.Discounts;
using SmartStore.Services.Helpers;
using SmartStore.Services.Localization;
using SmartStore.Services.Media;
using SmartStore.Services.Orders;
using SmartStore.Services.Search;
using SmartStore.Services.Security;
using SmartStore.Services.Seo;
using SmartStore.Services.Stores;
using SmartStore.Services.Tax;
using SmartStore.Web.Framework.Modelling;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Admin.Tests.Controllers
{
    // Binds BulkEditSave's parameters the way MVC binds them for the real action, then calls it.
    public class BulkEditBindingController : Controller
    {
        [HttpPost]
        public ActionResult BulkEditSave(
            [FromServices] ProductController products,
            [Bind(Prefix = "updated")] IEnumerable<BulkEditProductModel> updatedProducts,
            [Bind(Prefix = "deleted")] IEnumerable<BulkEditProductModel> deletedProducts)
        {
            return ModelState.IsValid ? products.BulkEditSave(updatedProducts, deletedProducts) : BadRequest(ModelState);
        }
    }

    [TestFixture]
    public class ProductControllerTests
    {
        private IEngine _previousEngine;
        private Mock<IProductService> _productService;
        private ProductController _controller;

        [SetUp]
        public void SetUp()
        {
            _previousEngine = Singleton<IEngine>.Instance;
            var engine = new Mock<IEngine>();
            engine.Setup(x => x.Resolve<ITypeFinder>(It.IsAny<string>())).Returns(NullTypeFinder.Instance);
            EngineContext.Replace(engine.Object);

            _productService = new Mock<IProductService>();

            var discountService = new Mock<IDiscountService>();
            discountService
                .Setup(x => x.GetAllDiscounts(It.IsAny<DiscountType?>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns(Enumerable.Empty<Discount>());

            // SaveStoreMappings and SaveAclMappings resolve their services through ICommonServices.
            var builder = new ContainerBuilder();
            builder.RegisterInstance(Mock.Of<IStoreMappingService>());
            builder.RegisterInstance(Mock.Of<IAclService>());

            var services = new Mock<ICommonServices>();
            services.SetupGet(x => x.Container).Returns(builder.Build());
            services.SetupGet(x => x.Notifier).Returns(Mock.Of<INotifier>());

            _controller = new ProductController(
                _productService.Object,
                Mock.Of<IProductTemplateService>(),
                Mock.Of<ICategoryService>(),
                Mock.Of<IManufacturerService>(),
                Mock.Of<ICustomerService>(),
                Mock.Of<IUrlRecordService>(),
                Mock.Of<IWorkContext>(),
                Mock.Of<ILanguageService>(),
                Mock.Of<ILocalizationService>(),
                Mock.Of<ILocalizedEntityService>(),
                Mock.Of<ISpecificationAttributeService>(),
                Mock.Of<IMediaService>(),
                Mock.Of<ITaxCategoryService>(),
                Mock.Of<IProductTagService>(),
                Mock.Of<ICopyProductService>(),
                Mock.Of<ICustomerActivityService>(),
                Mock.Of<IAclService>(),
                Mock.Of<IStoreService>(),
                Mock.Of<IStoreMappingService>(),
                new AdminAreaSettings(),
                Mock.Of<IDateTimeHelper>(),
                discountService.Object,
                Mock.Of<IProductAttributeService>(),
                Mock.Of<IRepository<ProductVariantAttributeCombination>>(),
                Mock.Of<IBackInStockSubscriptionService>(),
                Mock.Of<IShoppingCartService>(),
                Mock.Of<IProductAttributeFormatter>(),
                Mock.Of<IProductAttributeParser>(),
                new CatalogSettings(),
                Mock.Of<IDownloadService>(),
                Mock.Of<IDeliveryTimeService>(),
                Mock.Of<IQuantityUnitService>(),
                Mock.Of<IMeasureService>(),
                new MeasureSettings(),
                Mock.Of<IPriceFormatter>(),
                Mock.Of<IDbContext>(),
                Mock.Of<IEventPublisher>(),
                Mock.Of<IGenericAttributeService>(),
                services.Object,
                Mock.Of<ICountryService>(),
                Mock.Of<ICatalogSearchService>(),
                null,
                new SeoSettings(),
                new MediaSettings(),
                new SearchSettings());

            // Edit reads download flags from the posted form.
            var httpContext = new DefaultHttpContext();
            httpContext.Request.Form = new FormCollection(new Dictionary<string, StringValues>());
            _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            _controller.Services = services.Object;
        }

        [TearDown]
        public void TearDown()
        {
            EngineContext.Replace(_previousEngine);
        }

        [Test]
        public void Edit_post_updates_the_product_with_the_changed_name_and_price_and_redirects_back_to_edit()
        {
            var product = new Product { Id = 12, Name = "Old name", Price = 10m, OldPrice = 15m, Sku = "SKU-12" };
            _productService.Setup(x => x.GetProductById(12)).Returns(product);

            Product updated = null;
            string updatedName = null;
            decimal updatedPrice = 0;
            _productService
                .Setup(x => x.UpdateProduct(It.IsAny<Product>()))
                .Callback<Product>(x => { updated = x; updatedName = x.Name; updatedPrice = x.Price; });

            // The Info and Price tabs were opened, so their fields are posted.
            var model = new ProductModel
            {
                Id = 12,
                Name = "New name",
                Price = 49.99m,
                OldPrice = 15m,
                Sku = "SKU-12",
                LoadedTabs = new[] { "Info", "Price" }
            };

            var result = _controller.Edit(model, true, _controller.Request.Form);

            Assert.That(updated, Is.SameAs(product));
            Assert.That(updatedName, Is.EqualTo("New name"));
            Assert.That(updatedPrice, Is.EqualTo(49.99m));
            _productService.Verify(x => x.UpdateProduct(It.IsAny<Product>()), Times.Once);

            Assert.That(result, Is.TypeOf<RedirectToActionResult>());
            var redirect = (RedirectToActionResult)result;
            Assert.That(redirect.ActionName, Is.EqualTo("Edit"));
            Assert.That(redirect.RouteValues["id"], Is.EqualTo(12));
        }

        [Test]
        public void BulkEditSave_updates_the_posted_products_and_leaves_others_unchanged()
        {
            var first = new Product { Id = 1, Name = "First", Price = 10m, OldPrice = 12m, Sku = "A", StockQuantity = 5, Published = true };
            var second = new Product { Id = 2, Name = "Second", Price = 20m, OldPrice = 0m, Sku = "B", StockQuantity = 7, Published = true };
            var third = new Product { Id = 3, Name = "Third", Price = 30m, OldPrice = 0m, Sku = "C", StockQuantity = 9, Published = true };

            foreach (var p in new[] { first, second, third })
            {
                _productService.Setup(x => x.GetProductById(p.Id)).Returns(p);
            }

            var updatedPrices = new Dictionary<int, decimal>();
            _productService
                .Setup(x => x.UpdateProduct(It.IsAny<Product>()))
                .Callback<Product>(x => updatedPrices[x.Id] = x.Price);

            // The page posts the editable fields of each changed row; the third row was not changed.
            var result = _controller.BulkEditSave(
                new[]
                {
                    new BulkEditProductModel { Id = 1, Sku = "A", Price = 11.5m, OldPrice = 12m, StockQuantity = 5, Published = true },
                    new BulkEditProductModel { Id = 2, Sku = "B", Price = 19.99m, OldPrice = 0m, StockQuantity = 7, Published = true }
                },
                null);

            Assert.That(result, Is.TypeOf<JsonResult>());
            Assert.That(updatedPrices, Is.EqualTo(new Dictionary<int, decimal> { [1] = 11.5m, [2] = 19.99m }));
            Assert.That(first.Price, Is.EqualTo(11.5m));
            Assert.That(second.Price, Is.EqualTo(19.99m));
            Assert.That(third.Price, Is.EqualTo(30m));
            _productService.Verify(x => x.UpdateProduct(third), Times.Never);
            _productService.Verify(x => x.DeleteProduct(It.IsAny<Product>()), Times.Never);
        }

        [Test]
        public async Task BulkEditSave_binds_prices_invariantly_under_de_DE()
        {
            var product = new Product { Id = 1, Name = "First", Price = 10m, OldPrice = 0m, Sku = "A", StockQuantity = 5, Published = true };
            _productService.Setup(x => x.GetProductById(1)).Returns(product);

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddSingleton(_controller);
            builder.Services.AddControllers()
                .AddApplicationPart(typeof(BulkEditBindingController).Assembly)
                .AddSmartModelBinding();

            await using var app = builder.Build();
            // SetWorkingCultureAttribute sets the admin's working culture before model binding.
            app.Use((context, next) =>
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo("de-DE");
                return next(context);
            });
            app.UseRouting();
            app.MapControllerRoute("default", "{controller}/{action}");
            await app.StartAsync();

            // What BulkEdit.cshtml posts: <input type="number"> values are invariant and named in "__Invariant".
            var form = new[]
            {
                ("updated[0].Id", "1"), ("updated[0].Sku", "A-1"), ("updated[0].Price", "1234.5"), ("updated[0].OldPrice", "1500.25"),
                ("updated[0].StockQuantity", "12"), ("updated[0].Published", "true"),
                ("__Invariant", "updated[0].Price"), ("__Invariant", "updated[0].OldPrice"), ("__Invariant", "updated[0].StockQuantity")
            };

            using var client = app.GetTestClient();
            var response = await client.PostAsync("/BulkEditBinding/BulkEditSave",
                new FormUrlEncodedContent(form.Select(x => new KeyValuePair<string, string>(x.Item1, x.Item2))));

            Assert.That(response.IsSuccessStatusCode, Is.True, await response.Content.ReadAsStringAsync());
            Assert.That(product.Price, Is.EqualTo(1234.5m));
            Assert.That(product.OldPrice, Is.EqualTo(1500.25m));
            Assert.That(product.StockQuantity, Is.EqualTo(12));
            Assert.That(product.Sku, Is.EqualTo("A-1"));
        }
    }
}
