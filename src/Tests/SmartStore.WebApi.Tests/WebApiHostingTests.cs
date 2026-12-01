using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Infrastructure;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.WebApi.Caching;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Tests
{
    /// <summary>
    /// The plugin on a test host built like the store's: Autofac with the plugin's DependencyRegistrar,
    /// the HMAC scheme, MVC with the plugin assembly as application part, and conventional routes.
    /// The controllers below stand in for the plugin's controllers until #131 to #134 port them.
    /// </summary>
    [TestFixture]
    public class WebApiHostingTests
    {
        private const string PublicKey = "0123456789abcdef0123456789abcdef";
        private const string SecretKey = "fedcba9876543210fedcba9876543210";

        private IHost _host;
        private HttpClient _client;
        private DateTime _timestamp;

        [OneTimeSetUp]
        public async Task StartHost()
        {
            var customer = new Customer { Id = 5, Username = "api-user", Active = true };
            var customerService = new Mock<ICustomerService>();
            customerService.Setup(x => x.GetCustomerById(5)).Returns(customer);

            var products = new List<Product>
            {
                new Product { Id = 1, Name = "Shoe", Sku = "S-1" },
                new Product { Id = 2, Name = "Shirt", Sku = "S-2" }
            };
            var productRepository = new Mock<IRepository<Product>>();
            productRepository.SetupGet(x => x.Table).Returns(products.AsQueryable());

            var pluginAssembly = typeof(WebApiConfigurationProvider).Assembly;
            var typeFinder = new Mock<ITypeFinder>();
            typeFinder.Setup(x => x.GetAssemblies(It.IsAny<bool>())).Returns(new[] { pluginAssembly });
            typeFinder
                .Setup(x => x.FindClassesOfType(typeof(IWebApiConfigurationProvider), It.IsAny<IEnumerable<Assembly>>(), It.IsAny<bool>()))
                .Returns(new[] { typeof(WebApiConfigurationProvider) });

            // Built like Program.cs: routes are mapped before the host starts and runs the startup filters.
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
            builder.Host.ConfigureContainer<ContainerBuilder>(container =>
            {
                container.RegisterInstance(typeFinder.Object).As<ITypeFinder>();
                new DependencyRegistrar().Register(container, typeFinder.Object, true);
            });

            var services = builder.Services;
            services.AddMemoryCache();
            services.AddSingleton<WebApiCachingControllingData>();
            services.AddSingleton<WebApiCachingUserData>();
            services.AddSingleton(customerService.Object);
            services.AddSingleton(productRepository.Object);
            services.AddSmartStoreWebApiAuthentication();
            services.AddControllersWithViews()
                .AddApplicationPart(pluginAssembly)
                .AddApplicationPart(typeof(WebApiHostingTests).Assembly);

            var app = builder.Build();
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllerRoute("Default", "{controller}/{action}/{id?}");

            await app.StartAsync();
            _host = app;

            _client = _host.GetTestClient();

            var cache = _host.Services.GetRequiredService<IMemoryCache>();
            cache.Set(WebApiCachingControllingData.Key, new WebApiControllingCacheData { ValidMinutePeriod = 15, PluginVersion = "1.0", MaxTop = 120, MaxExpansionDepth = 8 });
            cache.Set(WebApiCachingUserData.Key, new List<WebApiUserCacheData>
            {
                new WebApiUserCacheData { GenericAttributeId = 1, CustomerId = 5, Enabled = true, PublicKey = PublicKey, SecretKey = SecretKey }
            });

            _timestamp = DateTime.UtcNow.AddMinutes(-5);
        }

        [OneTimeTearDown]
        public async Task StopHost()
        {
            _client.Dispose();
            await _host.StopAsync();
            _host.Dispose();
        }

        /// <summary>
        /// Signs as SmartStore.WebApi.Client does.
        /// </summary>
        private HttpRequestMessage CreateSignedRequest(HttpMethod method, string pathAndQuery, string accept = "application/json")
        {
            _timestamp = _timestamp.AddSeconds(1);
            var timestamp = _timestamp.ToString("o");
            var url = "http://localhost" + pathAndQuery;

            // The server compares the decoded URL.
            var message = string.Join("\n", method.Method.ToLower(), "", accept, WebUtility.UrlDecode(url.ToLower()), timestamp, PublicKey);
            var signature = Convert.ToBase64String(new HMACSHA256(Encoding.UTF8.GetBytes(SecretKey)).ComputeHash(Encoding.UTF8.GetBytes(message)));

            var request = new HttpRequestMessage(method, pathAndQuery);
            request.Headers.TryAddWithoutValidation("Authorization", "SmNetHmac1 " + signature);
            request.Headers.TryAddWithoutValidation("Accept", accept);
            request.Headers.Add("SmartStore-Net-Api-PublicKey", PublicKey);
            request.Headers.Add("SmartStore-Net-Api-Date", timestamp);

            return request;
        }

        private async Task<(HttpStatusCode, string)> SendSigned(HttpMethod method, string pathAndQuery, string accept = "application/json")
        {
            var response = await _client.SendAsync(CreateSignedRequest(method, pathAndQuery, accept));
            return (response.StatusCode, await response.Content.ReadAsStringAsync());
        }

        private static string Header(HttpResponseMessage response, string name)
        {
            return response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : null;
        }

        [Test]
        public async Task Metadata_lists_the_entity_sets_and_operations_of_the_old_model()
        {
            var response = await _client.GetAsync("/odata/v1/$metadata");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            var xml = XDocument.Parse(await response.Content.ReadAsStringAsync());
            var entitySets = xml.Descendants().Where(x => x.Name.LocalName == "EntitySet").Select(x => (string)x.Attribute("Name")).ToList();
            var actions = xml.Descendants().Where(x => x.Name.LocalName == "Action").Select(x => (string)x.Attribute("Name")).ToList();
            var functions = xml.Descendants().Where(x => x.Name.LocalName == "Function").Select(x => (string)x.Attribute("Name")).ToList();

            // The entity sets of the old WebApiConfigurationProvider and of the media operations.
            var expectedSets = new[]
            {
                "Addresses", "BlogComments", "BlogPosts", "Categories", "Countries", "Currencies", "Customers", "CustomerRoles",
                "CustomerRoleMappings", "DeliveryTimes", "Discounts", "Downloads", "GenericAttributes", "Languages", "LocalizedProperties",
                "Manufacturers", "MeasureDimensions", "MeasureWeights", "MediaFiles", "MediaFolders", "MediaTags", "MediaTracks",
                "NewsLetterSubscriptions", "OrderNotes", "Orders", "OrderItems", "PaymentMethods", "ProductAttributes", "ProductAttributeOptions",
                "ProductAttributeOptionsSets", "ProductBundleItems", "ProductCategories", "ProductManufacturers", "ProductPictures", "Products",
                "ProductSpecificationAttributes", "ProductTags", "ProductVariantAttributes", "ProductVariantAttributeValues",
                "ProductVariantAttributeCombinations", "QuantityUnits", "RelatedProducts", "ReturnRequests", "RewardPointsHistory", "Settings",
                "Shipments", "ShipmentItems", "ShippingMethods", "SpecificationAttributeOptions", "SpecificationAttributes", "StateProvinces",
                "Stores", "StoreMappings", "TaxCategories", "TierPrices", "UrlRecords", "SyncMappings",
                "FileItemInfos", "FolderNodeInfos"
            };
            Assert.That(entitySets, Is.EquivalentTo(expectedSets));

            // The actions and functions of the six former Init methods. "Infos" is bound to Order and to OrderItem.
            Assert.That(actions, Is.EquivalentTo(new[]
            {
                "Infos", "Pdf", "PaymentPending", "PaymentPaid", "PaymentRefund", "Cancel", "AddShipment", "CompleteOrder",
                "Infos",
                "Search", "FinalPrice", "LowestPrice", "CreateAttributeCombinations", "ManageAttributes",
                "GetFileByPath", "SearchFiles", "FileExists", "CheckUniqueFileName", "CountFiles", "CountFilesGrouped", "MoveFile", "CopyFile", "DeleteFile", "SaveFile",
                "FolderExists", "CreateFolder", "MoveFolder", "CopyFolder", "DeleteFolder", "CheckUniqueFolderName", "GetNodeByPath"
            }));
            Assert.That(functions, Is.EquivalentTo(new[] { "GetDeliveryDate", "GetFilesByIds", "Download", "GetRootNode" }));

            // Product.MergedDataValues stays out of the model.
            var product = xml.Descendants().Single(x => x.Name.LocalName == "EntityType" && (string)x.Attribute("Name") == "Product");
            Assert.That(product.Elements().Select(x => (string)x.Attribute("Name")), Does.Contain("Sku").And.Not.Contain("MergedDataValues"));
        }

        [Test]
        public async Task Unsigned_odata_request_is_refused_with_the_hmac_challenge()
        {
            var response = await _client.GetAsync("/odata/v1/Products");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(response.Headers.WwwAuthenticate.Single().Scheme, Is.EqualTo("SmNetHmac1"));
            Assert.That(Header(response, "SmartStore-Net-Api-HmacResultDesc"), Is.EqualTo(nameof(HmacResult.InvalidAuthorizationHeader)));
        }

        [Test]
        public async Task Unsigned_api_request_is_refused()
        {
            var response = await _client.GetAsync("/api/v1/Payments");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(response.Headers.WwwAuthenticate.Single().Scheme, Is.EqualTo("SmNetHmac1"));
        }

        [Test]
        public async Task Signed_odata_query_applies_query_options()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Products?$filter=Name%20eq%20'Shirt'&$select=Id,Sku");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body, Does.Contain("\"Sku\":\"S-2\"").And.Not.Contain("S-1").And.Not.Contain("\"Name\""));
        }

        [Test]
        public async Task Property_path_routes_to_GetProperty_with_the_property_name()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Products(2)/Sku");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body, Does.Contain("S-2"));
        }

        [Test]
        public async Task Navigation_paths_route_to_the_navigation_actions()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Products(2)/ProductCategories");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body, Is.EqualTo("Get 2"));

            (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Products(2)/ProductCategories(7)");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body, Is.EqualTo("Post 2/7"));

            // Delete without a related key removes all assignments (relatedKey 0).
            (status, body) = await SendSigned(HttpMethod.Delete, "/odata/v1/Products(2)/ProductCategories");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body, Is.EqualTo("Delete 2/0"));

            // Post requires the related key.
            (status, _) = await SendSigned(HttpMethod.Post, "/odata/v1/Products(2)/ProductCategories");
            Assert.That(status, Is.Not.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task Bound_action_is_called_without_a_namespace()
        {
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Products(2)/FinalPrice");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body, Does.Contain("9.99"));
        }

        [TestCase("json", "application/json", "\"SystemName\":\"Payments.Manual\"")]
        [TestCase("xml", "application/xml", "<SystemName>Payments.Manual</SystemName>")]
        public async Task Api_route_returns_the_format_asked_for(string format, string contentType, string expected)
        {
            var response = await _client.SendAsync(CreateSignedRequest(HttpMethod.Get, "/api/v1/Payments?$format=" + format, "*/*"));
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(response.Content.Headers.ContentType.MediaType, Is.EqualTo(contentType));
            Assert.That(body, Does.Contain(expected));
        }

        [Test]
        public async Task Api_controllers_are_not_reachable_through_conventional_routes()
        {
            var (status, _) = await SendSigned(HttpMethod.Get, "/Payments/GetMethods");

            Assert.That(status, Is.EqualTo(HttpStatusCode.NotFound));
        }

        [Test]
        public async Task Cors_preflight_allows_any_origin_and_exposes_the_api_headers()
        {
            var request = new HttpRequestMessage(HttpMethod.Options, "/odata/v1/Products");
            request.Headers.Add("Origin", "https://client.example.com");
            request.Headers.Add("Access-Control-Request-Method", "GET");
            request.Headers.Add("Access-Control-Request-Headers", "Authorization,SmartStore-Net-Api-PublicKey");
            var preflight = await _client.SendAsync(request);

            Assert.That((int)preflight.StatusCode, Is.LessThan(300));
            Assert.That(Header(preflight, "Access-Control-Allow-Origin"), Is.EqualTo("*"));

            var get = CreateSignedRequest(HttpMethod.Get, "/odata/v1/Products");
            get.Headers.Add("Origin", "https://client.example.com");
            var response = await _client.SendAsync(get);

            Assert.That(Header(response, "Access-Control-Expose-Headers"), Does.Contain("SmartStore-Net-Api-HmacResultId"));
        }
    }
}

namespace SmartStore.WebApi.Controllers.OData
{
    using Microsoft.AspNetCore.Mvc;
    using SmartStore.Core.Domain.Catalog;
    using SmartStore.Services.Catalog;
    using SmartStore.WebApi.Infrastructure;

    /// <summary>
    /// Stands in for the plugin's ProductsController until #131 ports it.
    /// </summary>
    public class ProductsController : WebApiEntityController<Product, IProductService>
    {
        [WebApiQueryable]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        public IActionResult GetProductCategories(int key)
        {
            return Content("Get " + key);
        }

        public IActionResult PostProductCategories(int key, int relatedKey)
        {
            return Content("Post " + key + "/" + relatedKey);
        }

        public IActionResult DeleteProductCategories(int key, int relatedKey = 0)
        {
            return Content("Delete " + key + "/" + relatedKey);
        }

        [HttpPost]
        public IActionResult FinalPrice(int key)
        {
            return Ok(9.99m);
        }
    }
}

namespace SmartStore.WebApi.Controllers.Api
{
    using System.Linq;
    using Microsoft.AspNetCore.Mvc;

    public class PaymentMethodInfo
    {
        public string SystemName { get; set; }
    }

    /// <summary>
    /// Stands in for the plugin's PaymentsController until #132 ports it.
    /// </summary>
    public class PaymentsController : ControllerBase
    {
        public IQueryable<PaymentMethodInfo> GetMethods()
        {
            return new[] { new PaymentMethodInfo { SystemName = "Payments.Manual" } }.AsQueryable();
        }
    }
}
