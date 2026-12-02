using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Search;
using SmartStore.Core.Security;
using SmartStore.Services;
using SmartStore.Services.Catalog;
using SmartStore.Services.Directory;
using SmartStore.Services.Search;
using SmartStore.Services.Search.Modelling;
using SmartStore.Services.Seo;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Tests
{
    /// <summary>
    /// The catalog OData controllers (#131) on the test host, over in-memory data that stands in for the database.
    /// </summary>
    public partial class WebApiHostingTests
    {
        private List<Product> _products;
        private Mock<IProductService> _productService;
        private Mock<ICategoryService> _categoryService;
        private Mock<IProductAttributeService> _productAttributeService;
        private Mock<ICatalogSearchService> _catalogSearchService;
        private CatalogSearchQuery _searchQuery;
        private string _searchOrigin;

        private void AddCatalogServices(IServiceCollection services)
        {
            _products = new List<Product>
            {
                new Product { Id = 1, Name = "Shoe", Sku = "S-1" },
                new Product { Id = 2, Name = "Shirt", Sku = "S-2", CreatedOnUtc = new DateTime(2023, 1, 2, 16, 0, 0, 203) },
                new Product { Id = 3, Name = "Boot", Sku = "B-3" },
                new Product { Id = 4, Name = "Gone", Sku = "G-4", Deleted = true }
            };
            _products[0].ProductCategories.Add(new ProductCategory { Id = 11, ProductId = 1, CategoryId = 7, DisplayOrder = 2 });

            var productRepository = new Mock<IRepository<Product>>();
            productRepository.SetupGet(x => x.Table).Returns(() => _products.AsQueryable());
            productRepository.Setup(x => x.GetByIdAsync(It.IsAny<object>())).ReturnsAsync((object id) => _products.FirstOrDefault(x => x.Id == (int)id));

            _productService = new Mock<IProductService>();
            _productService
                .Setup(x => x.GetProductPicturesByProductId(1, 0))
                .Returns(new List<ProductMediaFile> { new ProductMediaFile { Id = 21, ProductId = 1, MediaFileId = 31, DisplayOrder = 1 } });

            _categoryService = new Mock<ICategoryService>();
            _categoryService
                .Setup(x => x.GetProductCategoriesByProductId(It.IsAny<int>(), true))
                .Returns((int productId, bool _) => _products.Single(x => x.Id == productId).ProductCategories.ToList());

            _productAttributeService = new Mock<IProductAttributeService>();
            _productAttributeService
                .Setup(x => x.GetAllProductAttributes(0, 1, true))
                .Returns(new PagedList<ProductAttribute>(new List<ProductAttribute> { new ProductAttribute { Id = 50, Name = "Size" } }, 0, 1));
            _productAttributeService
                .Setup(x => x.InsertProductAttribute(It.IsAny<ProductAttribute>()))
                .Callback((ProductAttribute x) => x.Id = 51);

            var priceCalculationService = new Mock<IPriceCalculationService>();
            priceCalculationService
                .Setup(x => x.GetPreselectedPrice(It.Is<Product>(p => p.Id == 2), It.IsAny<Customer>(), It.IsAny<Currency>(), null))
                .Returns(9.99m);

            var workContext = new Mock<IWorkContext>();
            var commonServices = new Mock<ICommonServices>();
            commonServices.SetupGet(x => x.WorkContext).Returns(workContext.Object);

            // Stands in for CatalogSearchQueryFactory, which reads the term and the route of the current request.
            var queryFactory = new Mock<ICatalogSearchQueryFactory>();
            queryFactory
                .Setup(x => x.CreateFromQuery())
                .Returns(() =>
                {
                    var context = _host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
                    var routeData = context.GetRouteData();
                    _searchOrigin = routeData.GetRequiredString("controller") + "/" + routeData.GetRequiredString("action");

                    return new CatalogSearchQuery(new[] { "name" }, context.Request.Query["q"].ToString()).Slice(0, 500);
                });

            _catalogSearchService = new Mock<ICatalogSearchService>();
            _catalogSearchService
                .Setup(x => x.Search(It.IsAny<CatalogSearchQuery>(), It.IsAny<ProductLoadFlags>(), It.IsAny<bool>()))
                .Returns((CatalogSearchQuery query, ProductLoadFlags _, bool _) =>
                {
                    _searchQuery = query;
                    var hits = _products.Where(x => !x.Deleted && x.Name.Contains(query.Term, StringComparison.OrdinalIgnoreCase)).ToList();
                    return new CatalogSearchResult(null, query, hits.Count, hits.Select(x => x.Id).ToArray(), () => hits, null, null);
                });

            var deliveryTimeService = new Mock<IDeliveryTimeService>();
            var deliveryTime = new DeliveryTime { Id = 1, Name = "Fast" };
            deliveryTimeService.Setup(x => x.GetDeliveryTimeById(1)).Returns(deliveryTime);
            deliveryTimeService.Setup(x => x.GetDeliveryDate(deliveryTime)).Returns((new DateTime(2026, 12, 3), new DateTime(2026, 12, 5)));

            // Every permission but deleting products.
            var permissionService = new Mock<IPermissionService>();
            permissionService
                .Setup(x => x.Authorize(It.IsAny<string>(), It.IsAny<Customer>()))
                .Returns((string permission, Customer _) => permission != Permissions.Catalog.Product.Delete);

            services.AddHttpContextAccessor();
            services.AddSingleton(productRepository.Object);
            services.AddSingleton(_productService.Object);
            services.AddSingleton(_categoryService.Object);
            services.AddSingleton(_productAttributeService.Object);
            services.AddSingleton(priceCalculationService.Object);
            services.AddSingleton(new Mock<IUrlRecordService>().Object);
            services.AddSingleton(new Mock<IManufacturerService>().Object);
            services.AddSingleton(commonServices.Object);
            services.AddSingleton(queryFactory.Object);
            services.AddSingleton(_catalogSearchService.Object);
            services.AddSingleton(new SearchSettings { InstantSearchTermMinLength = 2 });
            services.AddSingleton(deliveryTimeService.Object);
            services.AddSingleton(permissionService.Object);
        }

        [Test]
        public async Task Products_query_expands_ProductCategories_and_skips_deleted_products()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Products?$top=5&$expand=ProductCategories&$orderby=Id");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);

            var products = (JArray)JObject.Parse(body)["value"];
            Assert.That(products.Select(x => (int)x["Id"]), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(products[0]["ProductCategories"].Select(x => (int)x["CategoryId"]), Is.EqualTo(new[] { 7 }));
            Assert.That(products[1]["ProductCategories"], Is.Empty);

            (status, _) = await SendSigned(HttpMethod.Get, "/odata/v1/Products(4)");
            Assert.That(status, Is.EqualTo(HttpStatusCode.NotFound));
        }

        [Test]
        public async Task ProductPictures_navigation_returns_the_product_pictures()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Products(1)/ProductPictures");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);

            var pictures = (JArray)JObject.Parse(body)["value"];
            Assert.That(pictures.Select(x => ((int)x["Id"], (int)x["MediaFileId"])), Is.EqualTo(new[] { (21, 31) }));

            // With a related key: the picture of that media file.
            (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Products(1)/ProductPictures(31)");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((int)JObject.Parse(body)["Id"], Is.EqualTo(21));
        }

        [Test]
        public async Task Patch_updates_only_the_sent_properties()
        {
            var product = _products.Single(x => x.Id == 3);
            var (status, body) = await SendSigned(new HttpMethod("PATCH"), "/odata/v1/Products(3)", json: "{\"Name\":\"Boot 2\"}");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((string)JObject.Parse(body)["Name"], Is.EqualTo("Boot 2"));
            Assert.That(product.Name, Is.EqualTo("Boot 2"));
            Assert.That(product.Sku, Is.EqualTo("B-3"));
            _productService.Verify(x => x.UpdateProduct(It.Is<Product>(p => p.Id == 3 && p.Name == "Boot 2")), Times.Once);
        }

        [Test]
        public async Task Put_binds_the_entity_from_the_body()
        {
            var (status, body) = await SendSigned(HttpMethod.Put, "/odata/v1/Products(2)", json: "{\"Id\":2,\"Name\":\"Shirt\",\"Sku\":\"S-2b\"}");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((string)JObject.Parse(body)["Sku"], Is.EqualTo("S-2b"));
            _productService.Verify(x => x.UpdateProduct(It.Is<Product>(p => p.Id == 2 && p.Sku == "S-2b")), Times.Once);

            // The key in the URL must match the body.
            (status, _) = await SendSigned(HttpMethod.Put, "/odata/v1/Products(1)", json: "{\"Id\":2,\"Name\":\"Shirt\"}");
            Assert.That(status, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task Search_binds_the_query_from_the_request_and_limits_it_to_MaxTop()
        {
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Products/Search?q=sho");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (string)x["Name"]), Is.EqualTo(new[] { "Shoe" }));
            Assert.That(_searchOrigin, Is.EqualTo("Products/Search"));
            Assert.That(_searchQuery.Term, Is.EqualTo("sho"));
            Assert.That(_searchQuery.Take, Is.EqualTo(120));

            // Shorter than InstantSearchTermMinLength.
            (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Products/Search?q=s");
            Assert.That(status, Is.EqualTo(HttpStatusCode.UnprocessableEntity), body);
            Assert.That(body, Does.Contain("minimum length"));
        }

        [Test]
        public async Task FinalPrice_action_returns_the_calculated_price()
        {
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Products(2)/FinalPrice");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((decimal)JObject.Parse(body)["value"], Is.EqualTo(9.99m));
        }

        [Test]
        public async Task ProductCategories_navigation_gets_assigns_and_removes_categories()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Products(1)/ProductCategories");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (int)x["Id"]), Is.EqualTo(new[] { 11 }));

            // Assigning an assigned category returns the assignment.
            (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Products(1)/ProductCategories(7)");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((int)JObject.Parse(body)["Id"], Is.EqualTo(11));

            // A new assignment takes its other properties from the optional body.
            (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Products(2)/ProductCategories(8)", json: "{\"DisplayOrder\":5}");
            Assert.That(status, Is.EqualTo(HttpStatusCode.Created), body);
            _categoryService.Verify(x => x.InsertProductCategory(It.Is<ProductCategory>(c => c.ProductId == 2 && c.CategoryId == 8 && c.DisplayOrder == 5)), Times.Once);

            // Delete without a related key removes all assignments.
            (status, body) = await SendSigned(HttpMethod.Delete, "/odata/v1/Products(1)/ProductCategories");
            Assert.That(status, Is.EqualTo(HttpStatusCode.NoContent), body);
            _categoryService.Verify(x => x.DeleteProductCategory(It.Is<ProductCategory>(c => c.Id == 11)), Times.Once);

            // Post requires the related key.
            (status, _) = await SendSigned(HttpMethod.Post, "/odata/v1/Products(2)/ProductCategories");
            Assert.That((int)status, Is.GreaterThanOrEqualTo(400));
        }

        [Test]
        public async Task ManageAttributes_reads_the_attributes_parameter()
        {
            var json = "{\"Synchronize\":false,\"Attributes\":[" +
                "{\"Name\":\"Size\",\"ControlTypeId\":1,\"IsRequired\":true,\"Values\":[{\"Name\":\"XL\",\"PriceAdjustment\":1.5}]}," +
                "{\"Name\":\"Color\",\"ControlTypeId\":2,\"Values\":[]}]}";
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Products(1)/ManageAttributes", json: json);

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);

            // Size exists, Color is created. IsRequired defaults to true, as in ManageAttributeType.
            _productAttributeService.Verify(x => x.InsertProductAttribute(It.Is<ProductAttribute>(a => a.Name == "Color")), Times.Once);
            _productAttributeService.Verify(x => x.InsertProductAttribute(It.Is<ProductAttribute>(a => a.Name == "Size")), Times.Never);

            var mappings = _products.Single(x => x.Id == 1).ProductVariantAttributes;
            Assert.That(mappings.Select(x => (x.ProductAttributeId, x.AttributeControlTypeId, x.IsRequired)), Is.EqualTo(new[] { (50, 1, true), (51, 2, true) }));
            Assert.That(mappings.First().ProductVariantAttributeValues.Select(x => (x.Name, x.PriceAdjustment)), Is.EqualTo(new[] { ("XL", 1.5m) }));
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (int)x["ProductAttributeId"]), Is.EqualTo(new[] { 50, 51 }));
        }

        [Test]
        public async Task GetDeliveryDate_function_returns_the_range()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/DeliveryTimes/GetDeliveryDate(Id=1)");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            var range = JObject.Parse(body);
            Assert.That((DateTime)range["Minimum"], Is.EqualTo(new DateTime(2026, 12, 3)));
            Assert.That((DateTime)range["Maximum"], Is.EqualTo(new DateTime(2026, 12, 5)));
        }

        [Test]
        public async Task Action_permission_is_checked()
        {
            var response = await _client.SendAsync(CreateSignedRequest(HttpMethod.Delete, "/odata/v1/Products(2)"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(Header(response, "SmartStore-Net-Api-HmacResultDesc"), Is.EqualTo(nameof(HmacResult.UserHasNoPermission)));
            _productService.Verify(x => x.DeleteProduct(It.IsAny<Product>()), Times.Never);
        }
    }
}
