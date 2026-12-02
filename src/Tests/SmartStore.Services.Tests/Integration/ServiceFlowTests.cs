using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.Blogs;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Cms;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.DataExchange;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Discounts;
using SmartStore.Core.Domain.Forums;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Messages;
using SmartStore.Core.Domain.News;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Payments;
using SmartStore.Core.Domain.Security;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Shipping;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Domain.Tasks;
using SmartStore.Core.Domain.Tax;
using SmartStore.Core.Domain.Themes;
using SmartStore.Core.Domain.Topics;
using SmartStore.Core.Events;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Logging;
using SmartStore.Core.Security;
using SmartStore.Core.Plugins;
using SmartStore.Core.Themes;
using SmartStore.Core.Search.Facets;
using SmartStore.Data;
using SmartStore.Data.Tests;
using SmartStore.Rules;
using SmartStore.Rules.Domain;
using SmartStore.Rules.Filters;
using SmartStore.Services.Affiliates;
using SmartStore.Services.Blogs;
using SmartStore.Services.Cart.Rules;
using SmartStore.Services.Catalog;
using SmartStore.Services.Cms;
using SmartStore.Services.Common;
using SmartStore.Services.Configuration;
using SmartStore.Services.Customers;
using SmartStore.Services.DataExchange.Export;
using SmartStore.Services.Directory;
using SmartStore.Services.Discounts;
using SmartStore.Services.Forums;
using SmartStore.Services.Helpers;
using SmartStore.Services.Hooks;
using SmartStore.Services.Localization;
using SmartStore.Services.Media;
using SmartStore.Services.Messages;
using SmartStore.Services.News;
using SmartStore.Services.Orders;
using SmartStore.Services.Payments;
using SmartStore.Services.Search;
using SmartStore.Services.Search.Extensions;
using SmartStore.Services.Security;
using SmartStore.Services.Seo;
using SmartStore.Services.Shipping;
using SmartStore.Services.Stores;
using SmartStore.Services.Tasks;
using SmartStore.Services.Tax;
using SmartStore.Services.Themes;
using SmartStore.Services.Topics;

namespace SmartStore.Services.Tests.Integration
{
    /// <summary>
    /// Runs service flows on a real context, on the database SMARTSTORE_TEST_DB selects (sqlserver | postgres), so lazy
    /// loading and LINQ translation run as in the shop. The unit tests mock the repositories with in-memory lists.
    /// Each test builds its services on a context of its own, like a request.
    /// </summary>
    [Category("Integration")]
    public class ServiceFlowTests : ServiceTest
    {
        private TestDatabase _db;
        private Shop _shop;
        private SmartObjectContext _ctx;
        private IEngine _previousEngine;
        private readonly Dictionary<Type, object> _engineServices = new Dictionary<Type, object>();

        private sealed class Shop
        {
            public int StoreId, CurrencyId, LanguageId, RegisteredRoleId, CategoryId, ManufacturerId;
            public int TieredProductId, DiscountedProductId, SizeValueId, SizeAttributeId;
            public int RedTagId, BlueTagId, HiddenTagId;
            public int ShopperId;
        }

        [OneTimeSetUp]
        public void CreateShop()
        {
            _db = TestDatabase.Create();
            DataSettings.Current.DataProvider = _db.DataProvider is PostgreSqlDataProvider ? "postgresql" : "sqlserver";
            DataSettings.Current.DataConnectionString = _db.ConnectionString;

            using var ctx = _db.CreateContext();
            _shop = Seed(ctx);
        }

        [OneTimeTearDown]
        public void DropShop()
        {
            DataSettings.Current.Reset();
            _db?.Dispose();
        }

        [SetUp]
        public void CreateContext()
        {
            _ctx = CreateContextWithHooks();

            _previousEngine = Singleton<IEngine>.Instance;
            _engineServices.Clear();
            EngineContext.Replace(new ServiceEngine(_engineServices));
        }

        [TearDown]
        public void DisposeContext()
        {
            EngineContext.Replace(_previousEngine);
            _ctx?.Dispose();
        }

        private SmartObjectContext CreateContextWithHooks()
        {
            var ctx = _db.CreateContext();

            // The shop sets the audit dates of new orders, cart items and so on with this hook. Without it they stay
            // at 0001-01-01, which PostgreSQL stores but SQL Server's datetime columns reject.
            ctx.DbHookHandler = new DefaultDbHookHandler(new[]
            {
                new Lazy<IDbSaveHook, HookMetadata>(() => new AuditableHook(), HookMetadata.Create<AuditableHook, ObjectContextBase>(typeof(IAuditable), true))
            });

            return ctx;
        }

        private void Flow(string name)
        {
            TestContext.Progress.WriteLine($"[{TestDatabase.ProviderName}] Flow: {name}");
        }

        private EfRepository<T> Repo<T>() where T : BaseEntity => new EfRepository<T>(_ctx);

        #region Seed

        private static readonly DateTime UtcToday = DateTime.UtcNow.Date;

        private static Shop Seed(SmartObjectContext ctx)
        {
            var shop = new Shop();
            var now = DateTime.UtcNow;

            var usd = new Currency { Name = "US Dollar", CurrencyCode = "USD", Rate = 1, DisplayLocale = "en-US", Published = true, CreatedOnUtc = now, UpdatedOnUtc = now };
            var store = new Store { Name = "Test store", Url = "http://localhost/", Hosts = "localhost", PrimaryStoreCurrency = usd, PrimaryExchangeRateCurrency = usd };
            var language = new Language { Name = "English", LanguageCulture = "en-US", UniqueSeoCode = "en", Published = true };
            var country = new Country { Name = "United States", TwoLetterIsoCode = "US", ThreeLetterIsoCode = "USA", NumericIsoCode = 840, AllowsBilling = true, AllowsShipping = true, Published = true };
            var registered = new CustomerRole { Name = "Registered", SystemName = SystemCustomerRoleNames.Registered, Active = true, IsSystemRole = true };
            var guests = new CustomerRole { Name = "Guests", SystemName = SystemCustomerRoleNames.Guests, Active = true, IsSystemRole = true };
            ctx.AddRange(usd, store, language, country, registered, guests);

            Customer AddCustomer(string email, DateTime createdOnUtc, DateTime lastActivityUtc, CustomerRole role, bool deleted = false)
            {
                var customer = new Customer
                {
                    CustomerGuid = Guid.NewGuid(),
                    Email = email,
                    Username = email,
                    Active = true,
                    Deleted = deleted,
                    CreatedOnUtc = createdOnUtc,
                    LastActivityDateUtc = lastActivityUtc
                };
                customer.CustomerRoleMappings.Add(new CustomerRoleMapping { CustomerRole = role });
                ctx.Add(customer);
                return customer;
            }

            // Registrations: two on one day, one a week before, a deleted one and a guest that do not count.
            AddCustomer("two-days-a@test.com", UtcToday.AddDays(-2).AddHours(1), now.AddDays(-1), registered);
            AddCustomer("two-days-b@test.com", UtcToday.AddDays(-2).AddHours(2), now.AddDays(-2), registered);
            AddCustomer("ten-days@test.com", UtcToday.AddDays(-10).AddHours(3), now.AddDays(-10), registered);
            AddCustomer("deleted@test.com", UtcToday.AddDays(-2).AddHours(3), now.AddDays(-100), registered, deleted: true);
            AddCustomer("guest@test.com", UtcToday.AddDays(-2).AddHours(4), now.AddDays(-30), guests);

            // The shopper registered long ago, outside the year the registration report covers.
            var shopper = AddCustomer("shopper@test.com", now.AddDays(-400), now.AddDays(-400), registered);
            var billing = NewAddress("Billing", country);
            var shipping = NewAddress("Shipping", country);
            shopper.Addresses.Add(billing);
            shopper.Addresses.Add(shipping);
            shopper.BillingAddress = billing;
            shopper.ShippingAddress = shipping;

            // Catalog.
            var category = new Category { Name = "Shirts", Published = true, CreatedOnUtc = now, UpdatedOnUtc = now };
            var manufacturer = new Manufacturer { Name = "Acme", Published = true, CreatedOnUtc = now, UpdatedOnUtc = now };
            var red = new ProductTag { Name = "red", Published = true };
            var blue = new ProductTag { Name = "blue", Published = true };
            var hidden = new ProductTag { Name = "hidden", Published = false };
            ctx.AddRange(category, manufacturer, red, blue, hidden);

            Product AddProduct(string name, decimal price, bool published = true, bool limitedToStores = false)
            {
                var product = new Product
                {
                    Name = name,
                    Price = price,
                    Published = published,
                    LimitedToStores = limitedToStores,
                    ProductType = ProductType.SimpleProduct,
                    Visibility = ProductVisibility.Full,
                    IsShipEnabled = true,
                    OrderMinimumQuantity = 1,
                    OrderMaximumQuantity = 100,
                    TaxCategoryId = 1,
                    CreatedOnUtc = now,
                    UpdatedOnUtc = now
                };
                product.ProductCategories.Add(new ProductCategory { Category = category });
                ctx.Add(product);
                return product;
            }

            // Tiered: 10, or 8 from three pieces; a size attribute adds 2.
            var tiered = AddProduct("Tiered shirt", 10M);
            tiered.HasTierPrices = true;
            tiered.TierPrices.Add(new TierPrice { Quantity = 3, Price = 8M, CalculationMethod = TierPriceCalculationMethod.Fixed });
            var sizeValue = new ProductVariantAttributeValue { Name = "L", PriceAdjustment = 2M };
            var size = new ProductVariantAttribute
            {
                ProductAttribute = new ProductAttribute { Name = "Size" },
                AttributeControlType = AttributeControlType.DropdownList
            };
            size.ProductVariantAttributeValues.Add(sizeValue);
            tiered.ProductVariantAttributes.Add(size);
            tiered.ProductManufacturers.Add(new ProductManufacturer { Manufacturer = manufacturer });
            tiered.ProductTags.Add(red);
            tiered.ProductTags.Add(blue);
            tiered.ProductTags.Add(hidden);

            // Discounted: 20 less 25%, at most five times per customer.
            var discounted = AddProduct("Discounted shirt", 20M);
            discounted.HasDiscountsApplied = true;
            discounted.AppliedDiscounts.Add(new Discount
            {
                Name = "25% off",
                DiscountType = DiscountType.AssignedToSkus,
                UsePercentage = true,
                DiscountPercentage = 25M,
                DiscountLimitation = DiscountLimitationType.NTimesPerCustomer,
                LimitationTimes = 5
            });
            discounted.ProductManufacturers.Add(new ProductManufacturer { Manufacturer = manufacturer });
            discounted.ProductTags.Add(red);

            var unpublished = AddProduct("Unpublished shirt", 12M, published: false);
            unpublished.ProductTags.Add(blue);

            var otherStore = AddProduct("Other store shirt", 30M, limitedToStores: true);
            otherStore.ProductTags.Add(red);

            // 5 off the order subtotal, valid from yesterday on.
            ctx.Add(new Discount { Name = "5 off", DiscountType = DiscountType.AssignedToOrderSubTotal, DiscountAmount = 5M, StartDateUtc = now.AddDays(-1) });
            // Expired: must not apply.
            ctx.Add(new Discount { Name = "Expired 50 off", DiscountType = DiscountType.AssignedToOrderSubTotal, DiscountAmount = 50M, EndDateUtc = now.AddDays(-1) });

            ctx.SaveChanges();

            ctx.Add(new StoreMapping { EntityName = "Product", EntityId = otherStore.Id, StoreId = store.Id + 1000 });

            // Cart: three tiered shirts in size L and one discounted shirt.
            var sizeXml = new ProductVariantAttributeSelection(size.Id, sizeValue.Id);
            ctx.Add(new ShoppingCartItem { Customer = shopper, Product = tiered, StoreId = store.Id, ShoppingCartType = ShoppingCartType.ShoppingCart, Quantity = 3, AttributesXml = sizeXml.Xml, CreatedOnUtc = now, UpdatedOnUtc = now });
            ctx.Add(new ShoppingCartItem { Customer = shopper, Product = discounted, StoreId = store.Id, ShoppingCartType = ShoppingCartType.ShoppingCart, Quantity = 1, CreatedOnUtc = now, UpdatedOnUtc = now });
            ctx.SaveChanges();

            shop.StoreId = store.Id;
            shop.CurrencyId = usd.Id;
            shop.LanguageId = language.Id;
            shop.RegisteredRoleId = registered.Id;
            shop.CategoryId = category.Id;
            shop.ManufacturerId = manufacturer.Id;
            shop.TieredProductId = tiered.Id;
            shop.DiscountedProductId = discounted.Id;
            shop.SizeAttributeId = size.Id;
            shop.SizeValueId = sizeValue.Id;
            shop.RedTagId = red.Id;
            shop.BlueTagId = blue.Id;
            shop.HiddenTagId = hidden.Id;
            shop.ShopperId = shopper.Id;
            return shop;
        }

        private static Address NewAddress(string name, Country country) => new Address
        {
            FirstName = name,
            LastName = "Tester",
            Email = name.ToLowerInvariant() + "@test.com",
            City = "Springfield",
            Address1 = "1 Main St",
            ZipPostalCode = "12345",
            Country = country,
            CreatedOnUtc = DateTime.UtcNow
        };

        /// <summary>
        /// The attributes XML a cart item stores for one selected attribute value.
        /// </summary>
        private sealed class ProductVariantAttributeSelection
        {
            public ProductVariantAttributeSelection(int attributeId, int valueId)
            {
                Xml = $"<Attributes><ProductVariantAttribute ID=\"{attributeId}\"><ProductVariantAttributeValue><Value>{valueId}</Value></ProductVariantAttributeValue></ProductVariantAttribute></Attributes>";
            }

            public string Xml { get; }
        }

        #endregion

        #region Services

        private Store Store => _ctx.Set<Store>().Find(_shop.StoreId);
        private Currency Currency => _ctx.Set<Currency>().Find(_shop.CurrencyId);
        private Language Language => _ctx.Set<Language>().Find(_shop.LanguageId);
        private Customer Shopper => _ctx.Set<Customer>().Find(_shop.ShopperId);

        private sealed class Services
        {
            public IWorkContext WorkContext;
            public IStoreContext StoreContext;
            public ICommonServices Common;
            public IGenericAttributeService GenericAttributes;
            public ProductAttributeService ProductAttributes;
            public ProductAttributeParser ProductAttributeParser;
            public DiscountService Discounts;
            public TaxService Tax;
            public ShippingService Shipping;
            public PriceCalculationService PriceCalculation;
            public OrderTotalCalculationService OrderTotals;
            public ShoppingCartService Cart;
            public Mock<IPaymentService> Payment;
            public TaxSettings TaxSettings;
        }

        private Services CreateServices()
        {
            var s = new Services();
            var store = Store;
            var currency = Currency;
            var language = Language;

            s.StoreContext = Mock.Of<IStoreContext>(x => x.CurrentStore == store);
            s.WorkContext = Mock.Of<IWorkContext>(x => x.WorkingCurrency == currency && x.WorkingLanguage == language && x.CurrentCustomer == Shopper);

            var common = new Mock<ICommonServices>();
            common.Setup(x => x.StoreContext).Returns(s.StoreContext);
            common.Setup(x => x.WorkContext).Returns(s.WorkContext);
            common.Setup(x => x.EventPublisher).Returns(Mock.Of<IEventPublisher>());
            common.Setup(x => x.Localization).Returns(Mock.Of<ILocalizationService>());
            common.Setup(x => x.StoreService).Returns(Mock.Of<IStoreService>(x => x.GetAllStores() == new List<Store> { store }));
            common.Setup(x => x.MessageFactory).Returns(Mock.Of<IMessageFactory>());
            common.Setup(x => x.Cache).Returns(NullCache.Instance);
            common.Setup(x => x.RequestCache).Returns(NullRequestCache.Instance);
            s.Common = common.Object;

            s.GenericAttributes = new GenericAttributeService(Repo<GenericAttribute>(), Mock.Of<IEventPublisher>(), Repo<Order>());
            _engineServices[typeof(IGenericAttributeService)] = s.GenericAttributes;

            s.ProductAttributes = new ProductAttributeService(NullRequestCache.Instance, Repo<ProductAttribute>(), Repo<ProductAttributeOption>(), Repo<ProductAttributeOptionsSet>(),
                Repo<ProductVariantAttribute>(), Repo<ProductVariantAttributeCombination>(), Repo<ProductVariantAttributeValue>(), Repo<ProductBundleItemAttributeFilter>(),
                Mock.Of<ILocalizedEntityService>());
            s.ProductAttributeParser = new ProductAttributeParser(s.ProductAttributes, Repo<ProductVariantAttributeCombination>(), NullRequestCache.Instance, NullCache.Instance, new PerformanceSettings());
            _engineServices[typeof(IProductAttributeParser)] = s.ProductAttributeParser;

            // Cart rule sets always match; the flows test discounts, not rules.
            var cartRules = Mock.Of<ICartRuleProvider>(x => x.RuleMatches(It.IsAny<IRulesContainer>(), It.IsAny<LogicalRuleOperator>()) == true);
            s.Discounts = new DiscountService(NullRequestCache.Instance, Repo<Discount>(), Repo<DiscountUsageHistory>(), s.StoreContext, s.GenericAttributes, cartRules);

            s.TaxSettings = new TaxSettings
            {
                ShippingIsTaxable = true,
                ShippingPriceIncludesTax = false,
                PaymentMethodAdditionalFeeIsTaxable = true,
                PricesIncludeTax = false,
                TaxDisplayType = TaxDisplayType.ExcludingTax,
                TaxBasedOn = TaxBasedOn.BillingAddress,
                ActiveTaxProviderSystemName = "FixedTaxRateTest"
            };
            var addresses = Mock.Of<IAddressService>();
            var shoppingCartSettings = new ShoppingCartSettings();
            var catalogSettings = new CatalogSettings();
            s.Tax = new TaxService(addresses, s.WorkContext, s.TaxSettings, shoppingCartSettings, PluginFinder.Current, Mock.Of<IGeoCountryLookup>(), ProviderManager);

            var productService = new Mock<IProductService>().Object;
            var shippingSettings = new ShippingSettings { ActiveShippingRateComputationMethodSystemNames = new List<string> { "FixedRateTestShippingRateComputationMethod" } };
            s.Shipping = new ShippingService(Repo<ShippingMethod>(), Repo<StoreMapping>(), s.ProductAttributeParser, productService, Mock.Of<ICheckoutAttributeParser>(),
                s.GenericAttributes, shippingSettings, Mock.Of<ISettingService>(), ProviderManager, s.Common, cartRules);

            s.PriceCalculation = new PriceCalculationService(s.Discounts, Mock.Of<ICategoryService>(), Mock.Of<IManufacturerService>(), s.ProductAttributeParser, productService,
                catalogSettings, s.ProductAttributes, Mock.Of<IDownloadService>(), s.Common, new HttpContextAccessor { HttpContext = new DefaultHttpContext() }, s.Tax, s.TaxSettings);

            s.Payment = new Mock<IPaymentService>();
            s.OrderTotals = new OrderTotalCalculationService(s.WorkContext, s.StoreContext, s.PriceCalculation, s.Tax, s.Shipping, Mock.Of<IProviderManager>(),
                Mock.Of<ICheckoutAttributeParser>(), s.Discounts, Mock.Of<IGiftCardService>(), s.GenericAttributes, s.Payment.Object, Mock.Of<ICurrencyService>(), s.ProductAttributeParser,
                s.TaxSettings, new RewardPointsSettings(), shippingSettings, shoppingCartSettings, catalogSettings);

            s.Cart = new ShoppingCartService(Repo<ShoppingCartItem>(), s.WorkContext, s.StoreContext, Mock.Of<ICurrencyService>(), productService, Mock.Of<ILocalizationService>(),
                s.ProductAttributeParser, s.ProductAttributes, Mock.Of<ICheckoutAttributeService>(), Mock.Of<ICheckoutAttributeParser>(), Mock.Of<IPriceFormatter>(),
                Mock.Of<ICustomerService>(), shoppingCartSettings, Mock.Of<IEventPublisher>(), Mock.Of<IPermissionService>(), Mock.Of<IAclService>(), Mock.Of<IStoreMappingService>(),
                s.GenericAttributes, Mock.Of<IDownloadService>(), catalogSettings, s.OrderTotals, NullRequestCache.Instance);
            _engineServices[typeof(IShoppingCartService)] = s.Cart;

            return s;
        }

        #endregion

        [Test]
        public void Price_and_order_totals_of_a_cart_with_tier_prices_attributes_and_discounts()
        {
            Flow("PriceCalculationService and OrderTotalCalculationService");
            var s = CreateServices();

            // The cart comes from the database; products, attributes, tier prices and discounts load lazily from there.
            var cart = Shopper.GetCartItems(ShoppingCartType.ShoppingCart, _shop.StoreId);
            Assert.That(cart, Has.Count.EqualTo(2));
            var tiered = cart.Single(x => x.Item.ProductId == _shop.TieredProductId);
            var discounted = cart.Single(x => x.Item.ProductId == _shop.DiscountedProductId);

            // Tier price 8 for three pieces, plus 2 for size L.
            Assert.That(s.PriceCalculation.GetUnitPrice(tiered, true), Is.EqualTo(10M));
            Assert.That(s.PriceCalculation.GetSubTotal(tiered, true), Is.EqualTo(30M));
            // 20 less 25%.
            Assert.That(s.PriceCalculation.GetUnitPrice(discounted, true), Is.EqualTo(15M));
            Assert.That(s.PriceCalculation.GetDiscountAmount(discounted, out var skuDiscount), Is.EqualTo(5M));
            Assert.That(skuDiscount?.Name, Is.EqualTo("25% off"));

            s.OrderTotals.GetShoppingCartSubTotal(cart, false, out var subTotalDiscount, out var appliedSubTotalDiscount, out var subTotalWithoutDiscount, out var subTotalWithDiscount);
            Assert.That(subTotalWithoutDiscount, Is.EqualTo(45M));
            Assert.That(subTotalDiscount, Is.EqualTo(5M));
            Assert.That(appliedSubTotalDiscount?.Name, Is.EqualTo("5 off"));
            Assert.That(subTotalWithDiscount, Is.EqualTo(40M));

            // Fixed test shipping rate 10; fixed test tax rate 10% on the discounted subtotal and on shipping.
            Assert.That(s.OrderTotals.GetShoppingCartShippingTotal(cart, false), Is.EqualTo(10M));
            Assert.That(s.OrderTotals.GetTaxTotal(cart), Is.EqualTo(5M));
            Assert.That(s.OrderTotals.GetShoppingCartTotal(cart).TotalAmount, Is.EqualTo(55M));
        }

        [Test]
        public void Tax_and_shipping_with_the_test_providers()
        {
            Flow("TaxService and ShippingService");
            var s = CreateServices();
            var customer = Shopper;
            var cart = customer.GetCartItems(ShoppingCartType.ShoppingCart, _shop.StoreId);

            // The tax address is the customer's billing address, loaded lazily with its country.
            var price = s.Tax.GetProductPrice(cart[0].Item.Product, 100M, true, customer, out var taxRate);
            Assert.That(taxRate, Is.EqualTo(10M));
            Assert.That(price, Is.EqualTo(110M));

            var options = s.Shipping.GetShippingOptions(cart, customer.ShippingAddress, "", _shop.StoreId);
            Assert.That(options.Success, Is.True, string.Join(" ", options.Errors));
            Assert.That(options.ShippingOptions.Select(x => x.Rate), Is.EqualTo(new[] { 10M, 10M }));
            Assert.That(options.ShippingOptions.Select(x => x.ShippingRateComputationMethodSystemName).Distinct(), Is.EqualTo(new[] { "FixedRateTestShippingRateComputationMethod" }));
        }

        [Test]
        public void PlaceOrder_saves_the_order_with_its_items_and_discount_usage()
        {
            Flow("OrderProcessingService.PlaceOrder");
            var s = CreateServices();
            var customer = Shopper;

            s.Payment.Setup(x => x.IsPaymentMethodActive("Payments.TestMethod", customer, It.IsAny<IList<OrganizedShoppingCartItem>>(), _shop.StoreId)).Returns(true);
            s.Payment.Setup(x => x.PreProcessPayment(It.IsAny<ProcessPaymentRequest>())).Returns(new PreProcessPaymentResult());
            s.Payment.Setup(x => x.ProcessPayment(It.IsAny<ProcessPaymentRequest>())).Returns(new ProcessPaymentResult { NewPaymentStatus = PaymentStatus.Pending });
            s.Payment.Setup(x => x.GetMaskedCreditCardNumber(It.IsAny<string>())).Returns("");

            var customerService = new CustomerService(Repo<Customer>(), Repo<CustomerRole>(), Repo<CustomerRoleMapping>(), Repo<GenericAttribute>(), Repo<RewardPointsHistory>(),
                Repo<ShoppingCartItem>(), s.GenericAttributes, new Lazy<RewardPointsSettings>(() => new RewardPointsSettings()), s.Common,
                new HttpContextAccessor { HttpContext = new DefaultHttpContext() }, Mock.Of<IUserAgent>(), new CustomerSettings(), new Lazy<IGdprTool>(Mock.Of<IGdprTool>));
            var encryption = new Mock<IEncryptionService>();
            encryption.Setup(x => x.EncryptText(It.IsAny<string>(), It.IsAny<string>())).Returns((string text, string key) => text ?? "");
            var orderService = new OrderService(Repo<Order>(), Repo<OrderItem>(), Repo<OrderNote>(), Repo<Product>(), Repo<RecurringPayment>(), Repo<Customer>(), Repo<ReturnRequest>(), Mock.Of<IEventPublisher>());

            // Cart and item warnings are the shopping cart service's own tests; here they stay empty.
            var cartService = new Mock<IShoppingCartService>();
            cartService.Setup(x => x.GetCartItems(It.IsAny<Customer>(), It.IsAny<ShoppingCartType>(), It.IsAny<int?>()))
                .Returns((Customer c, ShoppingCartType t, int? storeId) => s.Cart.GetCartItems(c, t, storeId));
            cartService.Setup(x => x.GetShoppingCartWarnings(It.IsAny<IList<OrganizedShoppingCartItem>>(), It.IsAny<string>(), It.IsAny<bool>())).Returns(new List<string>());
            cartService.Setup(x => x.GetShoppingCartItemWarnings(It.IsAny<Customer>(), It.IsAny<ShoppingCartType>(), It.IsAny<Product>(), It.IsAny<int>(), It.IsAny<string>(),
                It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<ProductBundleItem>(), It.IsAny<IList<OrganizedShoppingCartItem>>()))
                .Returns(new List<string>());
            _engineServices[typeof(IShoppingCartService)] = cartService.Object;

            var processing = new OrderProcessingService(orderService, Mock.Of<IWebHelper>(), Mock.Of<ILocalizationService>(), Mock.Of<ILanguageService>(),
                Mock.Of<IProductService>(), s.Payment.Object, s.OrderTotals, s.PriceCalculation, Mock.Of<IPriceFormatter>(), s.ProductAttributeParser,
                Mock.Of<IProductAttributeFormatter>(x => x.FormatAttributes(It.IsAny<Product>(), It.IsAny<string>(), It.IsAny<Customer>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>()) == "Size: L"),
                Mock.Of<IGiftCardService>(), cartService.Object, Mock.Of<ICheckoutAttributeFormatter>(x => x.FormatAttributes(It.IsAny<string>(), It.IsAny<Customer>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>()) == ""),
                Mock.Of<ICheckoutAttributeParser>(), s.Shipping, Mock.Of<IShipmentService>(), s.Tax, customerService, s.Discounts, encryption.Object,
                s.WorkContext, s.StoreContext, Mock.Of<IMessageFactory>(), Mock.Of<ICustomerActivityService>(), Mock.Of<ICurrencyService>(), Mock.Of<IAffiliateService>(),
                Mock.Of<IEventPublisher>(), s.GenericAttributes, Mock.Of<INewsLetterSubscriptionService>(), Mock.Of<IDownloadService>(),
                new RewardPointsSettings(), new OrderSettings(), s.TaxSettings, new LocalizationSettings(), new ShoppingCartSettings(), new CatalogSettings());

            // PlaceOrder turns exceptions into error messages; keep them for the failure message.
            var exceptions = new List<Exception>();
            var logger = new Mock<ILogger>();
            logger.Setup(x => x.IsEnabledFor(It.IsAny<LogLevel>())).Returns(true);
            logger.Setup(x => x.Log(It.IsAny<LogLevel>(), It.IsAny<Exception>(), It.IsAny<string>(), It.IsAny<object[]>()))
                .Callback((LogLevel level, Exception ex, string message, object[] args) => { if (ex != null) exceptions.Add(ex); });
            processing.Logger = logger.Object;

            var result = processing.PlaceOrder(new ProcessPaymentRequest
            {
                StoreId = _shop.StoreId,
                CustomerId = customer.Id,
                PaymentMethodSystemName = "Payments.TestMethod"
            }, new Dictionary<string, string>());

            Assert.That(result.Errors, Is.Empty, string.Join(Environment.NewLine, exceptions));
            Assert.That(result.PlacedOrder, Is.Not.Null);

            using var ctx = _db.CreateContext();
            var order = ctx.Set<Order>().Single(x => x.Id == result.PlacedOrder.Id);
            Assert.That(order.CustomerId, Is.EqualTo(customer.Id));
            Assert.That(order.OrderSubtotalExclTax, Is.EqualTo(45M));
            Assert.That(order.OrderSubTotalDiscountExclTax, Is.EqualTo(5M));
            Assert.That(order.OrderShippingExclTax, Is.EqualTo(10M));
            Assert.That(order.OrderTax, Is.EqualTo(5M));
            Assert.That(order.OrderTotal, Is.EqualTo(55M));
            Assert.That(order.BillingAddress.FirstName, Is.EqualTo("Billing"));
            Assert.That(order.ShippingAddress.FirstName, Is.EqualTo("Shipping"));
            // The order keeps copies, not the customer's addresses.
            Assert.That(order.BillingAddressId, Is.Not.EqualTo(customer.BillingAddress.Id));
            Assert.That(order.OrderItems.OrderBy(x => x.ProductId).Select(x => (x.ProductId, x.Quantity, x.UnitPriceExclTax, x.PriceExclTax)), Is.EqualTo(new[]
            {
                (_shop.TieredProductId, 3, 10M, 30M),
                (_shop.DiscountedProductId, 1, 15M, 15M)
            }.OrderBy(x => x.Item1)));
            Assert.That(order.DiscountUsageHistory.Select(x => x.Discount.Name).OrderBy(x => x), Is.EqualTo(new[] { "25% off", "5 off" }));
            Assert.That(order.OrderNotes, Is.Not.Empty);
        }

        [Test]
        public void Catalog_search_with_filters_and_facets()
        {
            Flow("LinqCatalogSearchService with filters and facets");
            var s = CreateServices();

            var manufacturers = new ManufacturerService(NullRequestCache.Instance, Repo<Manufacturer>(), Repo<ProductManufacturer>(), Repo<Product>(), Repo<StoreMapping>(),
                Repo<AclRecord>(), s.WorkContext, s.StoreContext);
            var productService = new ProductService(Repo<Product>(), Repo<RelatedProduct>(), Repo<CrossSellProduct>(), Repo<TierPrice>(), Repo<ProductMediaFile>(),
                Repo<ProductVariantAttributeCombination>(), Repo<ProductBundleItem>(), Repo<ShoppingCartItem>(), s.ProductAttributes, s.ProductAttributeParser, _ctx,
                new LocalizationSettings(), s.Common);
            var search = new LinqCatalogSearchService(s.Common, productService, Repo<Product>(), Repo<LocalizedProperty>(), Repo<StoreMapping>(), Repo<AclRecord>(),
                Mock.Of<IDeliveryTimeService>(), manufacturers, Mock.Of<ICategoryService>());

            var query = new CatalogSearchQuery()
                .HasStoreId(_shop.StoreId)
                .WithLanguage(Language)
                .WithCurrency(Currency)
                .PublishedOnly(true)
                .WithVisibility(ProductVisibility.Full)
                .WithCategoryIds(null, _shop.CategoryId)
                .PriceBetween(5M, 25M)
                .SortBy(ProductSortingEnum.PriceDesc)
                .BuildFacetMap(true)
                .WithFacet(new FacetDescriptor("manufacturerid"))
                .WithFacet(new FacetDescriptor("price"));

            var result = search.Search(query);

            // The unpublished shirt and the 30 shirt of another store drop out.
            Assert.That(result.TotalHitsCount, Is.EqualTo(2));
            Assert.That(result.Hits.Select(x => x.Name), Is.EqualTo(new[] { "Discounted shirt", "Tiered shirt" }));
            Assert.That(result.Facets["manufacturerid"].Facets.Select(x => x.Value.Label), Is.EqualTo(new[] { "Acme" }));
            Assert.That(result.Facets["price"].Facets, Is.Not.Empty);

            var byManufacturer = search.Search(new CatalogSearchQuery().HasStoreId(_shop.StoreId).PublishedOnly(true).WithManufacturerIds(null, _shop.ManufacturerId).SortBy(ProductSortingEnum.NameAsc));
            Assert.That(byManufacturer.Hits.Select(x => x.Name), Is.EqualTo(new[] { "Discounted shirt", "Tiered shirt" }));
        }

        [Test]
        public void Target_group_rules_on_days_since_last_activity()
        {
            Flow("TargetGroupService rules with DiffDays descriptors (current time in the query)");
            var s = CreateServices();
            var service = new TargetGroupService(Mock.Of<IRuleFactory>(), Repo<Customer>(), s.Common);

            FilterExpression Rule(string descriptor, RuleOperator op, object value) => new FilterExpression
            {
                Descriptor = (FilterDescriptor)service.RuleDescriptors.FindDescriptor(descriptor),
                Operator = op,
                Value = value
            };

            // Deleted customers never match.
            var inactive = service.ProcessFilter(Rule("LastActivityDays", RuleOperator.GreaterThan, 5)).Select(x => x.Email).OrderBy(x => x).ToList();
            Assert.That(inactive, Is.EqualTo(new[] { "guest@test.com", "shopper@test.com", "ten-days@test.com" }));

            var recent = service.ProcessFilter(Rule("CreatedDays", RuleOperator.LessThanOrEqualTo, 2)).Select(x => x.Email).OrderBy(x => x).ToList();
            Assert.That(recent, Is.SupersetOf(new[] { "guest@test.com", "two-days-a@test.com", "two-days-b@test.com" }));
            Assert.That(recent, Has.None.EqualTo("ten-days@test.com"));

            // Combined with a navigation rule, in one query.
            var group = new FilterExpressionGroup(typeof(Customer)) { LogicalOperator = LogicalRuleOperator.And };
            group.AddExpressions(new[]
            {
                Rule("LastActivityDays", RuleOperator.GreaterThan, 5),
                Rule("IsInCustomerRole", RuleOperator.In, new List<int> { _shop.RegisteredRoleId })
            });
            Assert.That(service.ProcessFilter(group).Select(x => x.Email).OrderBy(x => x), Is.EqualTo(new[] { "shopper@test.com", "ten-days@test.com" }));

            // DateTime.UtcNow written inline in a query translates on both providers.
            var inline = _ctx.Set<Customer>()
                .Where(x => !x.Deleted && x.LastActivityDateUtc < DateTime.UtcNow.AddDays(-5))
                .Select(x => x.Email)
                .OrderBy(x => x)
                .ToList();
            Assert.That(inline, Is.EqualTo(inactive));
        }

        [Test]
        public void Customer_report_counts_registrations_grouped_by_day()
        {
            Flow("CustomerReportService registrations grouped by day");
            var registered = _ctx.Set<CustomerRole>().Find(_shop.RegisteredRoleId);
            var customerService = Mock.Of<ICustomerService>(x => x.GetCustomerRoleBySystemName(SystemCustomerRoleNames.Registered) == registered);
            var dateTimeHelper = new Mock<IDateTimeHelper>();
            dateTimeHelper.Setup(x => x.ConvertToUserTime(It.IsAny<DateTime>())).Returns((DateTime d) => d);
            var service = new CustomerReportService(Repo<Customer>(), Repo<Order>(), customerService, dateTimeHelper.Object);

            var byDay = service.GetRegisteredCustomersDate()
                .Where(x => x.Count > 0)
                .OrderBy(x => x.Date)
                .Select(x => (x.Date, x.Count))
                .ToList();
            Assert.That(byDay, Is.EqualTo(new[] { (UtcToday.AddDays(-10), 1), (UtcToday.AddDays(-2), 2) }));

            Assert.That(service.GetCustomerRegistrations(UtcToday.AddDays(-3), null), Is.EqualTo(2));
            Assert.That(service.GetRegisteredCustomersReport(30), Is.EqualTo(3));
        }

        [Test]
        public void ProductTag_counts_per_store()
        {
            Flow("ProductTagService tag counts");
            var service = new ProductTagService(Repo<ProductTag>(), Repo<StoreMapping>(), NullCache.Instance);

            // red: both published shirts here, plus the other store's shirt when every store counts. blue: the unpublished shirt does not count.
            Assert.That(service.GetProductCount(_shop.RedTagId, _shop.StoreId), Is.EqualTo(2));
            Assert.That(service.GetProductCount(_shop.RedTagId, 0), Is.EqualTo(3));
            Assert.That(service.GetProductCount(_shop.BlueTagId, _shop.StoreId), Is.EqualTo(1));
            Assert.That(service.GetProductCount(_shop.HiddenTagId, _shop.StoreId), Is.EqualTo(0));
            Assert.That(service.GetProductCount(_shop.HiddenTagId, _shop.StoreId, includeHidden: true), Is.EqualTo(1));
        }

        [Test]
        public void Product_pictures_by_product_ids_keep_the_first_pictures_per_product()
        {
            Flow("ProductService.GetProductPicturesByProductIds");
            var ids = new Dictionary<string, int>();
            int firstId, secondId, unrequestedId, withoutPicturesId;

            using (var setup = CreateContextWithHooks())
            {
                Product AddProduct(string name)
                {
                    var product = new Product { Name = name, ProductType = ProductType.SimpleProduct, Published = true };
                    setup.Add(product);
                    setup.SaveChanges();
                    return product;
                }

                // One save per picture, so the ids follow the order of the calls.
                void AddPicture(string key, Product product, int displayOrder)
                {
                    var file = new MediaFile
                    {
                        Name = key + ".png", Extension = "png", MimeType = "image/png", MediaType = "image", Size = 3,
                        MediaStorage = new MediaStorage { Data = new byte[] { 1, 2, (byte)displayOrder } }
                    };
                    var picture = new ProductMediaFile { ProductId = product.Id, MediaFile = file, DisplayOrder = displayOrder };
                    setup.Add(picture);
                    setup.SaveChanges();
                    ids[key] = picture.Id;
                }

                var first = AddProduct("Flow pictures first");
                AddPicture("first-a", first, 2);
                AddPicture("first-b", first, 1);
                // Ties with first-a: the lower id comes first, so a limit of three keeps first-a and drops first-c.
                AddPicture("first-c", first, 2);
                AddPicture("first-d", first, 0);

                var second = AddProduct("Flow pictures second");
                AddPicture("second-a", second, 5);
                AddPicture("second-b", second, 5);

                var unrequested = AddProduct("Flow pictures unrequested");
                AddPicture("unrequested-a", unrequested, 0);

                firstId = first.Id;
                secondId = second.Id;
                unrequestedId = unrequested.Id;
                withoutPicturesId = AddProduct("Flow pictures none").Id;
            }

            var productService = Construct<ProductService>(Repo<Product>(), Repo<ProductMediaFile>(), _ctx);
            var requested = new[] { secondId, withoutPicturesId, firstId };

            string[] Keys(IEnumerable<ProductMediaFile> pictures) => pictures.Select(x => ids.Single(id => id.Value == x.Id).Key).ToArray();

            var all = productService.GetProductPicturesByProductIds(requested);
            Assert.That(all.Keys, Is.EquivalentTo(new[] { firstId, secondId }));
            Assert.That(Keys(all[firstId]), Is.EqualTo(new[] { "first-d", "first-b", "first-a", "first-c" }));
            Assert.That(Keys(all[secondId]), Is.EqualTo(new[] { "second-a", "second-b" }));
            Assert.That(all[firstId].Select(x => x.MediaFile.Name), Is.EqualTo(new[] { "first-d.png", "first-b.png", "first-a.png", "first-c.png" }));

            var limited = productService.GetProductPicturesByProductIds(requested, 3);
            Assert.That(limited.Keys, Is.EquivalentTo(new[] { firstId, secondId }));
            Assert.That(Keys(limited[firstId]), Is.EqualTo(new[] { "first-d", "first-b", "first-a" }));
            Assert.That(Keys(limited[secondId]), Is.EqualTo(new[] { "second-a", "second-b" }));

            var one = productService.GetProductPicturesByProductIds(requested, 1, MediaLoadFlags.WithBlob);
            Assert.That(Keys(one[firstId]), Is.EqualTo(new[] { "first-d" }));
            Assert.That(Keys(one[secondId]), Is.EqualTo(new[] { "second-a" }));
            Assert.That(one[firstId].Single().MediaFile.MediaStorage.Data, Is.EqualTo(new byte[] { 1, 2, 0 }));
            Assert.That(one[secondId].Single().MediaFile.MediaStorage.Data, Is.EqualTo(new byte[] { 1, 2, 5 }));

            Assert.That(productService.GetProductPicturesByProductIds(new[] { unrequestedId }, 0).Count, Is.EqualTo(0));
        }

        [Test]
        public void Remove_a_customer_address_and_a_product_tag_loaded_in_another_context()
        {
            Flow("Remove a customer address and a product tag loaded in another context");

            int customerId, productId;
            using (var setup = _db.CreateContext())
            {
                var country = setup.Set<Country>().First();
                var customer = new Customer { CustomerGuid = Guid.NewGuid(), Email = "mover@test.com", Active = true, CreatedOnUtc = DateTime.UtcNow, LastActivityDateUtc = DateTime.UtcNow };
                var home = NewAddress("Home", country);
                var work = NewAddress("Work", country);
                customer.Addresses.Add(home);
                customer.Addresses.Add(work);
                customer.BillingAddress = home;
                customer.ShippingAddress = work;

                var product = new Product { Name = "Tagged", ProductType = ProductType.SimpleProduct, Published = true, CreatedOnUtc = DateTime.UtcNow, UpdatedOnUtc = DateTime.UtcNow };
                product.ProductTags.Add(new ProductTag { Name = "keep", Published = true });
                product.ProductTags.Add(new ProductTag { Name = "drop", Published = true });
                setup.AddRange(customer, product);
                setup.SaveChanges();
                customerId = customer.Id;
                productId = product.Id;
            }

            Address homeElsewhere;
            ProductTag dropElsewhere;
            using (var other = _db.CreateContext())
            {
                homeElsewhere = other.Set<Address>().Single(x => x.FirstName == "Home" && x.Email == "home@test.com" && other.Set<Customer>().Any(c => c.Id == customerId && c.Addresses.Any(a => a.Id == x.Id)));
                dropElsewhere = other.Set<ProductTag>().Single(x => x.Name == "drop");
            }

            var loaded = _ctx.Set<Customer>().Find(customerId);
            loaded.RemoveAddress(homeElsewhere);
            Assert.That(loaded.BillingAddress, Is.Null);

            var tagged = _ctx.Set<Product>().Find(productId);
            var tagService = new ProductTagService(Repo<ProductTag>(), Repo<StoreMapping>(), NullCache.Instance);
            tagService.UpdateProductTags(tagged, tagged.ProductTags.Where(x => x.Id != dropElsewhere.Id).Select(x => x.Name).ToArray());
            _ctx.SaveChanges();

            using var check = _db.CreateContext();
            var customerAfter = check.Set<Customer>().Find(customerId);
            Assert.That(customerAfter.Addresses.Select(x => x.FirstName), Is.EqualTo(new[] { "Work" }));
            Assert.That(customerAfter.BillingAddress, Is.Null);
            Assert.That(customerAfter.ShippingAddress.FirstName, Is.EqualTo("Work"));
            Assert.That(check.Set<Product>().Find(productId).ProductTags.Select(x => x.Name), Is.EqualTo(new[] { "keep" }));
        }

        #region Store-mapped and ACL-filtered queries

        private int OtherStoreId => _shop.StoreId + 1000;

        /// <summary>
        /// Saves three entities of a store-mapped kind. "shared" is not limited to stores but still has mappings for this
        /// and another store, so the services' store-mapping joins return it twice and must remove the duplicate. "here" is
        /// limited to this store; "elsewhere" is limited to another store and never matches.
        /// </summary>
        private void SeedStoreMapped<T>(T shared, T here, T elsewhere) where T : BaseEntity, IStoreMappingSupported
        {
            shared.LimitedToStores = false;
            here.LimitedToStores = true;
            elsewhere.LimitedToStores = true;

            using var ctx = CreateContextWithHooks();
            ctx.AddRange(shared, here, elsewhere);
            ctx.SaveChanges();

            var entityName = typeof(T).Name;
            ctx.AddRange(
                new StoreMapping { EntityName = entityName, EntityId = shared.Id, StoreId = _shop.StoreId },
                new StoreMapping { EntityName = entityName, EntityId = shared.Id, StoreId = OtherStoreId },
                new StoreMapping { EntityName = entityName, EntityId = here.Id, StoreId = _shop.StoreId },
                new StoreMapping { EntityName = entityName, EntityId = elsewhere.Id, StoreId = OtherStoreId });
            ctx.SaveChanges();
        }

        /// <summary>
        /// The names this fixture's flows seed for store-mapped entities, in the order given.
        /// </summary>
        private static string[] Seeded(IEnumerable<string> names) => names.Where(x => x != null && x.StartsWith("Flow ")).ToArray();

        // In each flow "shared" is saved first, so the old group-by-Id dedup sorted it first. The services' own sorts put
        // "here" first, so the expected order shows that the service sorts on top of the dedup.
        private static readonly string[] HereThenShared = { "Flow here", "Flow shared" };

        [Test]
        public void Store_mapped_lists_remove_join_duplicates()
        {
            Flow("Store-mapped lists: countries, topics, checkout attributes, news, payment and shipping methods, message templates, blog posts, menus");
            var s = CreateServices();
            var storeId = _shop.StoreId;
            var now = DateTime.UtcNow;

            Country NewCountry(string name, int displayOrder, string iso) => new Country
            {
                Name = name, DisplayOrder = displayOrder, Published = true, AllowsBilling = true, AllowsShipping = true,
                TwoLetterIsoCode = iso, ThreeLetterIsoCode = iso + "X"
            };
            SeedStoreMapped(NewCountry("Flow shared", 2, "XS"), NewCountry("Flow here", 1, "XH"), NewCountry("Flow elsewhere", 0, "XE"));
            var countries = new CountryService(s.Common, Repo<Country>(), Repo<StoreMapping>()) { QuerySettings = DbQuerySettings.Default };
            Assert.That(Seeded(countries.GetAllCountries().Select(x => x.Name)), Is.EqualTo(HereThenShared));

            Topic NewTopic(string title, int priority) => new Topic { SystemName = title.Replace(" ", ""), Title = title, Body = title, Priority = priority, IsPublished = true };
            SeedStoreMapped(NewTopic("Flow shared", 2), NewTopic("Flow here", 1), NewTopic("Flow elsewhere", 0));
            var topics = new TopicService(s.Common, Repo<Topic>(), Repo<StoreMapping>(), Mock.Of<IStoreMappingService>(), Repo<AclRecord>(), new SeoSettings()) { QuerySettings = DbQuerySettings.Default };
            Assert.That(Seeded(topics.GetAllTopics(storeId).Select(x => x.Title)), Is.EqualTo(HereThenShared));
            var topicPage = topics.GetAllTopics(storeId, 1, 1);
            Assert.That(topicPage.TotalCount, Is.EqualTo(2));
            Assert.That(topicPage.Select(x => x.Title), Is.EqualTo(new[] { "Flow shared" }));

            CheckoutAttribute NewCheckoutAttribute(string name, int displayOrder) => new CheckoutAttribute
            {
                Name = name, TextPrompt = name, IsActive = true, DisplayOrder = displayOrder, AttributeControlType = AttributeControlType.DropdownList
            };
            SeedStoreMapped(NewCheckoutAttribute("Flow shared", 2), NewCheckoutAttribute("Flow here", 1), NewCheckoutAttribute("Flow elsewhere", 0));
            var checkoutAttributes = new CheckoutAttributeService(Repo<CheckoutAttribute>(), Repo<CheckoutAttributeValue>(), Repo<StoreMapping>(), Mock.Of<IEventPublisher>()) { QuerySettings = DbQuerySettings.Default };
            Assert.That(Seeded(checkoutAttributes.GetAllCheckoutAttributes(storeId).Select(x => x.Name)), Is.EqualTo(HereThenShared));

            // Newest first.
            NewsItem NewNews(string title, int daysAgo) => new NewsItem { Title = title, Short = title, Full = title, Published = true, CreatedOnUtc = now.AddDays(-daysAgo) };
            SeedStoreMapped(NewNews("Flow shared", 2), NewNews("Flow here", 1), NewNews("Flow elsewhere", 0));
            var news = new NewsService(Repo<NewsItem>(), Repo<StoreMapping>());
            Assert.That(Seeded(news.GetAllNews(storeId, 0, int.MaxValue).Select(x => x.Title)), Is.EqualTo(HereThenShared));
            var newsPage = news.GetAllNews(storeId, 1, 1);
            Assert.That(newsPage.TotalCount, Is.EqualTo(2));
            Assert.That(newsPage.Select(x => x.Title), Is.EqualTo(new[] { "Flow shared" }));

            PaymentMethod NewPaymentMethod(string systemName) => new PaymentMethod { PaymentMethodSystemName = systemName };
            SeedStoreMapped(NewPaymentMethod("Flow shared"), NewPaymentMethod("Flow here"), NewPaymentMethod("Flow elsewhere"));
            var payments = new PaymentService(Repo<PaymentMethod>(), Repo<StoreMapping>(), Mock.Of<IStoreMappingService>(), new PaymentSettings(), Mock.Of<ICartRuleProvider>(),
                Mock.Of<IProviderManager>(), s.Common, Mock.Of<ITypeFinder>());
            Assert.That(Seeded(payments.GetAllPaymentMethods(storeId).Keys), Is.EquivalentTo(HereThenShared));

            ShippingMethod NewShippingMethod(string name, int displayOrder) => new ShippingMethod { Name = name, DisplayOrder = displayOrder };
            SeedStoreMapped(NewShippingMethod("Flow shared", 2), NewShippingMethod("Flow here", 1), NewShippingMethod("Flow elsewhere", 0));
            s.Shipping.QuerySettings = DbQuerySettings.Default;
            Assert.That(Seeded(s.Shipping.GetAllShippingMethods(null, storeId).Select(x => x.Name)), Is.EqualTo(HereThenShared));

            // Sorted by name.
            MessageTemplate NewTemplate(string name) => new MessageTemplate { Name = name, To = "to@test.com", Subject = name, Body = name, IsActive = true };
            SeedStoreMapped(NewTemplate("Flow shared"), NewTemplate("Flow here"), NewTemplate("Flow elsewhere"));
            var templates = new MessageTemplateService(NullRequestCache.Instance, Repo<StoreMapping>(), Mock.Of<ILanguageService>(), Mock.Of<ILocalizedEntityService>(),
                Mock.Of<IStoreMappingService>(), Repo<MessageTemplate>()) { QuerySettings = DbQuerySettings.Default };
            Assert.That(Seeded(templates.GetAllMessageTemplates(storeId).Select(x => x.Name)), Is.EqualTo(HereThenShared));

            // Newest first.
            BlogPost NewBlogPost(string title, int daysAgo) => new BlogPost { Title = title, Intro = title, Body = title, IsPublished = true, CreatedOnUtc = now.AddDays(-daysAgo) };
            SeedStoreMapped(NewBlogPost("Flow shared", 2), NewBlogPost("Flow here", 1), NewBlogPost("Flow elsewhere", 0));
            var blogs = new BlogService(Repo<BlogPost>(), Repo<StoreMapping>(), new SeoSettings());
            Assert.That(Seeded(blogs.GetAllBlogPosts(storeId, null, null, 0, int.MaxValue).Select(x => x.Title)), Is.EqualTo(HereThenShared));
            var blogPage = blogs.GetAllBlogPosts(storeId, null, null, 1, 1);
            Assert.That(blogPage.TotalCount, Is.EqualTo(2));
            Assert.That(blogPage.Select(x => x.Title), Is.EqualTo(new[] { "Flow shared" }));

            MenuRecord NewMenu(string title, int displayOrder) => new MenuRecord { SystemName = title.Replace(" ", ""), Title = title, DisplayOrder = displayOrder };
            var sharedMenu = NewMenu("Flow shared", 2);
            SeedStoreMapped(sharedMenu, NewMenu("Flow here", 1), NewMenu("Flow elsewhere", 0));
            MenuItemRecord NewMenuItem(string title) => new MenuItemRecord { MenuId = sharedMenu.Id, ProviderName = "entity", Title = title };
            SeedStoreMapped(NewMenuItem("Flow shared"), NewMenuItem("Flow here"), NewMenuItem("Flow elsewhere"));
            var menus = new MenuStorage(Repo<MenuRecord>(), Repo<MenuItemRecord>(), Repo<StoreMapping>(), Repo<AclRecord>(), s.Common);
            Assert.That(Seeded(menus.GetAllMenus(null, storeId).Select(x => x.Title)), Is.EqualTo(HereThenShared));
            Assert.That(Seeded(menus.GetMenuItems(sharedMenu.Id, storeId).Select(x => x.Title)), Is.EquivalentTo(HereThenShared));
            Assert.That(Seeded(menus.GetMenuItems(sharedMenu.SystemName, storeId).Select(x => x.Title)), Is.EquivalentTo(HereThenShared));
        }

        [Test]
        public void Category_and_manufacturer_lists_remove_join_duplicates()
        {
            Flow("CategoryService and ManufacturerService store- and ACL-filtered lists");
            var s = CreateServices();
            var now = DateTime.UtcNow;

            int parentId;
            using (var setup = CreateContextWithHooks())
            {
                var parent = new Category { Name = "Flow parent", Published = true, CreatedOnUtc = now, UpdatedOnUtc = now };
                setup.Add(parent);
                setup.SaveChanges();
                parentId = parent.Id;
            }

            Category NewCategory(string name, int displayOrder) => new Category { Name = name, ParentCategoryId = parentId, DisplayOrder = displayOrder, Published = true, CreatedOnUtc = now, UpdatedOnUtc = now };
            var sharedCategory = NewCategory("Flow shared", 2);
            SeedStoreMapped(sharedCategory, NewCategory("Flow here", 1), NewCategory("Flow elsewhere", 0));

            Manufacturer NewManufacturer(string name) => new Manufacturer { Name = name, Published = true, CreatedOnUtc = now, UpdatedOnUtc = now };
            var sharedManufacturer = NewManufacturer("Flow shared");
            SeedStoreMapped(sharedManufacturer, NewManufacturer("Flow here"), NewManufacturer("Flow elsewhere"));

            // Two products in the shared category and of the shared manufacturer; the one saved second comes first.
            int firstId, secondId;
            using (var setup = CreateContextWithHooks())
            {
                Product NewProduct(string name, int displayOrder)
                {
                    var product = new Product { Name = name, ProductType = ProductType.SimpleProduct, Visibility = ProductVisibility.Full, Published = true, CreatedOnUtc = now, UpdatedOnUtc = now };
                    product.ProductCategories.Add(new ProductCategory { CategoryId = sharedCategory.Id, DisplayOrder = displayOrder });
                    product.ProductManufacturers.Add(new ProductManufacturer { ManufacturerId = sharedManufacturer.Id, DisplayOrder = displayOrder });
                    setup.Add(product);
                    return product;
                }

                var second = NewProduct("Flow second", 2);
                var first = NewProduct("Flow first", 1);
                setup.SaveChanges();
                firstId = first.Id;
                secondId = second.Id;
            }

            var categories = new CategoryService(NullRequestCache.Instance, NullCache.Instance, Repo<Category>(), Repo<ProductCategory>(), Repo<Product>(), Repo<AclRecord>(),
                Repo<StoreMapping>(), s.WorkContext, s.StoreContext, Mock.Of<IEventPublisher>(), Mock.Of<IStoreMappingService>(), Mock.Of<IAclService>(), Mock.Of<ICustomerService>(),
                Mock.Of<IStoreService>(), Mock.Of<ICatalogSearchService>()) { QuerySettings = DbQuerySettings.Default };

            Assert.That(categories.GetAllCategoriesByParentCategoryId(parentId).Select(x => x.Name), Is.EqualTo(HereThenShared));
            var categoryPage = categories.GetAllCategories("Flow", 0, 2, storeId: _shop.StoreId);
            Assert.That(categoryPage.TotalCount, Is.EqualTo(3));
            Assert.That(categoryPage.Select(x => x.Name), Is.EqualTo(new[] { "Flow parent", "Flow here" }));
            Assert.That(categories.GetProductCategoriesByCategoryId(sharedCategory.Id, 0, int.MaxValue).Select(x => x.ProductId), Is.EqualTo(new[] { firstId, secondId }));

            var manufacturers = new ManufacturerService(NullRequestCache.Instance, Repo<Manufacturer>(), Repo<ProductManufacturer>(), Repo<Product>(), Repo<StoreMapping>(),
                Repo<AclRecord>(), s.WorkContext, s.StoreContext) { QuerySettings = DbQuerySettings.Default };

            Assert.That(manufacturers.GetProductManufacturersByManufacturerId(sharedManufacturer.Id, 0, int.MaxValue).Select(x => x.ProductId), Is.EqualTo(new[] { firstId, secondId }));
            var manufacturerPage = manufacturers.GetProductManufacturersByManufacturerId(sharedManufacturer.Id, 1, 1);
            Assert.That(manufacturerPage.TotalCount, Is.EqualTo(2));
            Assert.That(manufacturerPage.Select(x => x.ProductId), Is.EqualTo(new[] { secondId }));
            Assert.That(manufacturers.GetProductManufacturersByProductId(firstId).Select(x => x.Manufacturer.Name), Is.EqualTo(new[] { "Flow shared" }));
            Assert.That(manufacturers.GetProductManufacturersByProductIds(new[] { firstId, secondId }).Select(x => (x.Key, x.Value.Count)), Is.EqualTo(new[] { (firstId, 1), (secondId, 1) }.OrderBy(x => x.Item1)));
        }

        [Test]
        public void ProductService_load_flags_low_stock_and_applied_discounts()
        {
            Flow("ProductService load flags, low stock products and applied discounts");
            var s = CreateServices();
            var productService = new ProductService(Repo<Product>(), Repo<RelatedProduct>(), Repo<CrossSellProduct>(), Repo<TierPrice>(), Repo<ProductMediaFile>(),
                Repo<ProductVariantAttributeCombination>(), Repo<ProductBundleItem>(), Repo<ShoppingCartItem>(), s.ProductAttributes, s.ProductAttributeParser, _ctx,
                new LocalizationSettings(), s.Common);

            // Without lazy loading, the navigations below hold only what the load flags included.
            _ctx.ChangeTracker.LazyLoadingEnabled = false;
            var flags = ProductLoadFlags.WithCategories | ProductLoadFlags.WithManufacturers | ProductLoadFlags.WithAttributes | ProductLoadFlags.WithAttributeValues
                | ProductLoadFlags.WithBundleItems | ProductLoadFlags.WithSpecificationAttributes | ProductLoadFlags.WithTierPrices | ProductLoadFlags.WithTags
                | ProductLoadFlags.WithDiscounts;
            var products = productService.GetProductsByIds(new[] { _shop.DiscountedProductId, _shop.TieredProductId }, flags);

            Assert.That(products.Select(x => x.Id), Is.EqualTo(new[] { _shop.DiscountedProductId, _shop.TieredProductId }));
            var tiered = products[1];
            Assert.That(tiered.ProductCategories.Select(x => x.Category.Name), Is.EqualTo(new[] { "Shirts" }));
            Assert.That(tiered.ProductManufacturers.Select(x => x.Manufacturer.Name), Is.EqualTo(new[] { "Acme" }));
            Assert.That(tiered.ProductVariantAttributes.Select(x => x.ProductAttribute.Name), Is.EqualTo(new[] { "Size" }));
            Assert.That(tiered.ProductVariantAttributes.SelectMany(x => x.ProductVariantAttributeValues).Select(x => x.Name), Is.EqualTo(new[] { "L" }));
            Assert.That(tiered.TierPrices.Select(x => x.Quantity), Is.EqualTo(new[] { 3 }));
            Assert.That(tiered.ProductTags.Select(x => x.Name).OrderBy(x => x), Is.EqualTo(new[] { "blue", "hidden", "red" }));
            Assert.That(products[0].AppliedDiscounts.Select(x => x.Name), Is.EqualTo(new[] { "25% off" }));
            _ctx.ChangeTracker.LazyLoadingEnabled = true;

            var discounts = productService.GetAppliedDiscountsByProductIds(new[] { _shop.DiscountedProductId });
            Assert.That(discounts[_shop.DiscountedProductId].Select(x => x.Name), Is.EqualTo(new[] { "25% off" }));
            Assert.That(discounts[_shop.DiscountedProductId].Single().RuleSets, Is.Empty);

            // Two sold-out attribute combinations join the product twice.
            using (var setup = CreateContextWithHooks())
            {
                var lowStock = new Product
                {
                    Name = "Flow low stock", ProductType = ProductType.SimpleProduct, ManageInventoryMethod = ManageInventoryMethod.ManageStockByAttributes,
                    CreatedOnUtc = DateTime.UtcNow, UpdatedOnUtc = DateTime.UtcNow
                };
                lowStock.ProductVariantAttributeCombinations.Add(new ProductVariantAttributeCombination { AttributesXml = "<Attributes>1</Attributes>", StockQuantity = 0 });
                lowStock.ProductVariantAttributeCombinations.Add(new ProductVariantAttributeCombination { AttributesXml = "<Attributes>2</Attributes>", StockQuantity = 0 });
                setup.Add(lowStock);
                setup.SaveChanges();
            }

            Assert.That(productService.GetLowStockProducts().Count(x => x.Name == "Flow low stock"), Is.EqualTo(1));
        }

        [Test]
        public void Forum_groups_topics_and_search_remove_join_duplicates()
        {
            Flow("ForumService groups and active topics, LinqForumSearchService");
            var s = CreateServices();
            var now = DateTime.UtcNow;

            ForumGroup NewGroup(string name, int displayOrder) => new ForumGroup { Name = name, DisplayOrder = displayOrder, CreatedOnUtc = now, UpdatedOnUtc = now };
            var groups = new[] { NewGroup("Flow shared", 2), NewGroup("Flow here", 1), NewGroup("Flow elsewhere", 0) };
            SeedStoreMapped(groups[0], groups[1], groups[2]);

            // One forum, topic and post per group. The newest post and the subject that sorts first are the ones of "here".
            using (var setup = CreateContextWithHooks())
            {
                foreach (var (group, hoursAgo, subject) in new[] { (groups[0], 2, "Flow topic 2"), (groups[1], 1, "Flow topic 1"), (groups[2], 0, "Flow topic 0") })
                {
                    var forum = new Forum { ForumGroupId = group.Id, Name = group.Name, CreatedOnUtc = now, UpdatedOnUtc = now };
                    var topic = new ForumTopic
                    {
                        Forum = forum, CustomerId = _shop.ShopperId, Subject = subject, TopicTypeId = (int)ForumTopicType.Normal, Published = true,
                        LastPostTime = now.AddHours(-hoursAgo), CreatedOnUtc = now, UpdatedOnUtc = now
                    };
                    setup.Add(new ForumPost { ForumTopic = topic, CustomerId = _shop.ShopperId, Text = subject, IPAddress = "", Published = true, CreatedOnUtc = now, UpdatedOnUtc = now });
                }

                setup.SaveChanges();
            }

            var forums = new ForumService(Repo<ForumGroup>(), Repo<Forum>(), Repo<ForumTopic>(), Repo<ForumPost>(), Repo<PrivateMessage>(), Repo<ForumSubscription>(),
                Repo<StoreMapping>(), Repo<AclRecord>(), new ForumSettings(), Repo<Customer>(), s.GenericAttributes, Mock.Of<ICustomerService>(),
                new Lazy<IUrlRecordService>(Mock.Of<IUrlRecordService>), s.Common) { QuerySettings = DbQuerySettings.Default };

            Assert.That(Seeded(forums.GetAllForumGroups(_shop.StoreId).Select(x => x.Name)), Is.EqualTo(HereThenShared));
            Assert.That(forums.GetActiveTopics(0, 10).Select(x => x.Subject), Is.EqualTo(new[] { "Flow topic 1", "Flow topic 2" }));
            Assert.That(forums.GetActiveTopics(0, 1).Select(x => x.Subject), Is.EqualTo(new[] { "Flow topic 1" }));

            var search = new LinqForumSearchService(Repo<ForumPost>(), Repo<ForumTopic>(), Repo<Forum>(), Repo<ForumGroup>(), Repo<StoreMapping>(), Repo<AclRecord>(),
                forums, s.Common, new CustomerSettings()) { QuerySettings = DbQuerySettings.Default };
            var result = search.Search(new ForumSearchQuery().HasStoreId(_shop.StoreId).SortBy(ForumTopicSorting.SubjectAsc).Slice(0, 10));

            Assert.That(result.TotalHitsCount, Is.EqualTo(2));
            Assert.That(result.HitsEntityIds.Select(id => _ctx.Set<ForumPost>().Find(id).ForumTopic.Subject), Is.EqualTo(new[] { "Flow topic 1", "Flow topic 2" }));
        }

        [Test]
        public void Customer_export_preview_eager_loads_addresses_and_roles()
        {
            Flow("DataExporter customer export preview");
            var s = CreateServices();

            var languages = new Mock<ILanguageService>();
            languages.Setup(x => x.GetAllLanguages(It.IsAny<bool>(), It.IsAny<int>())).Returns(new List<Language> { Language });

            var exporter = Construct<DataExporter>(s.Common, _ctx, languages.Object, Repo<Customer>(), Repo<Order>(), Repo<ShoppingCartItem>(), Repo<NewsLetterSubscription>());

            var profile = new Core.Domain.ExportProfile { Name = "Flow customers", ProviderSystemName = "Flow.Customers", FolderName = "~/App_Data/_temp/ServiceFlowTests" };
            var provider = new Provider<IExportProvider>(new Lazy<IExportProvider, ProviderMetadata>(
                () => Mock.Of<IExportProvider>(x => x.EntityType == ExportEntityType.Customer),
                new ProviderMetadata { SystemName = profile.ProviderSystemName }));
            var request = new DataExportRequest(profile, provider) { HasPermission = true };
            request.EntitiesToExport.Add(_shop.ShopperId);

            // The export reads untracked entities, which cannot load lazily: everything below comes from its includes.
            _ctx.ChangeTracker.LazyLoadingEnabled = false;
            var result = exporter.Preview(request, 0);

            Assert.That(result.TotalRecords, Is.EqualTo(1));
            var record = (IDictionary<string, object>)result.Data.Single();
            var customer = (Customer)record["Entity"];
            Assert.That(customer.Id, Is.EqualTo(_shop.ShopperId));
            Assert.That(customer.BillingAddress.FirstName, Is.EqualTo("Billing"));
            Assert.That(customer.Addresses.Select(x => (x.FirstName, x.Country.TwoLetterIsoCode)).OrderBy(x => x.FirstName), Is.EqualTo(new[] { ("Billing", "US"), ("Shipping", "US") }));
            var roles = ((IEnumerable<object>)record["CustomerRoles"]).Select(x => (CustomerRole)((IDictionary<string, object>)x)["Entity"]);
            Assert.That(roles.Select(x => x.SystemName), Is.EqualTo(new[] { SystemCustomerRoleNames.Registered }));
        }

        #region Customers grouped by their orders, posts and cart items

        /// <summary>
        /// Saves customers with the given emails, each in the given role, and returns them by email.
        /// </summary>
        private Dictionary<string, Customer> SeedCustomers(SmartObjectContext setup, string roleSystemName, params string[] emails)
        {
            var role = setup.Set<CustomerRole>().Single(x => x.SystemName == roleSystemName);
            var customers = emails.ToDictionary(x => x, x =>
            {
                // Registered long ago, like the shopper, so the registration report does not count them.
                var customer = new Customer { CustomerGuid = Guid.NewGuid(), Email = x, Username = x, Active = true, CreatedOnUtc = DateTime.UtcNow.AddDays(-400), LastActivityDateUtc = DateTime.UtcNow };
                customer.CustomerRoleMappings.Add(new CustomerRoleMapping { CustomerRole = role });
                return customer;
            });
            setup.AddRange(customers.Values);
            setup.SaveChanges();
            return customers;
        }

        [Test]
        public void Customer_export_filters_on_amount_spent_and_number_of_orders()
        {
            Flow("DataExporter customer filters HasSpentAtLeastAmount and HasPlacedAtLeastOrders");
            var s = CreateServices();

            // Every single order is below 50; only the sums per customer reach it.
            Dictionary<string, Customer> customers;
            using (var setup = CreateContextWithHooks())
            {
                customers = SeedCustomers(setup, SystemCustomerRoleNames.Registered,
                    "flow-big-spender@test.com", "flow-frequent@test.com", "flow-once@test.com", "flow-no-orders@test.com");
                var country = setup.Set<Country>().First();

                void AddOrders(string email, params decimal[] totals)
                {
                    foreach (var total in totals)
                    {
                        setup.Add(new Order { OrderGuid = Guid.NewGuid(), Customer = customers[email], BillingAddress = NewAddress("Order", country), OrderTotal = total, StoreId = _shop.StoreId });
                    }
                }

                AddOrders("flow-big-spender@test.com", 30M, 40M);
                AddOrders("flow-frequent@test.com", 5M, 5M, 5M);
                AddOrders("flow-once@test.com", 45M);
                setup.SaveChanges();
            }

            var languages = new Mock<ILanguageService>();
            languages.Setup(x => x.GetAllLanguages(It.IsAny<bool>(), It.IsAny<int>())).Returns(new List<Language> { Language });
            var exporter = Construct<DataExporter>(s.Common, _ctx, languages.Object, Repo<Customer>(), Repo<Order>(), Repo<ShoppingCartItem>(), Repo<NewsLetterSubscription>());

            string[] Export(ExportFilter filter)
            {
                var profile = new Core.Domain.ExportProfile
                {
                    Name = "Flow customers", ProviderSystemName = "Flow.Customers", FolderName = "~/App_Data/_temp/ServiceFlowTests", Filtering = XmlHelper.Serialize(filter)
                };
                var provider = new Provider<IExportProvider>(new Lazy<IExportProvider, ProviderMetadata>(
                    () => Mock.Of<IExportProvider>(x => x.EntityType == ExportEntityType.Customer),
                    new ProviderMetadata { SystemName = profile.ProviderSystemName }));
                var request = new DataExportRequest(profile, provider) { HasPermission = true };
                request.EntitiesToExport = customers.Values.Select(x => x.Id).ToList();

                var result = exporter.Preview(request, 0);
                var emails = result.Data.Select(x => ((Customer)((IDictionary<string, object>)x)["Entity"]).Email).ToArray();
                Assert.That(result.TotalRecords, Is.EqualTo(emails.Length));
                return emails;
            }

            // Sorted by id, the order in which the customers were saved.
            Assert.That(Export(new ExportFilter { HasSpentAtLeastAmount = 50M }), Is.EqualTo(new[] { "flow-big-spender@test.com" }));
            Assert.That(Export(new ExportFilter { HasSpentAtLeastAmount = 45M }), Is.EqualTo(new[] { "flow-big-spender@test.com", "flow-once@test.com" }));
            Assert.That(Export(new ExportFilter { HasPlacedAtLeastOrders = 2 }), Is.EqualTo(new[] { "flow-big-spender@test.com", "flow-frequent@test.com" }));
            Assert.That(Export(new ExportFilter { HasPlacedAtLeastOrders = 3 }), Is.EqualTo(new[] { "flow-frequent@test.com" }));
            Assert.That(Export(new ExportFilter { HasSpentAtLeastAmount = 10M, HasPlacedAtLeastOrders = 2 }), Is.EqualTo(new[] { "flow-big-spender@test.com", "flow-frequent@test.com" }));
        }

        [Test]
        public void Forum_customer_facet_ranks_customers_by_number_of_posts()
        {
            Flow("FacetUtility.GetCustomersByNumberOfPosts");
            var now = DateTime.UtcNow;

            using (var setup = CreateContextWithHooks())
            {
                var posters = SeedCustomers(setup, SystemCustomerRoleNames.Registered, "flow-poster-one@test.com", "flow-poster-three@test.com", "flow-poster-two@test.com");
                var guest = SeedCustomers(setup, SystemCustomerRoleNames.Guests, "flow-poster-guest@test.com").Values.Single();
                // Limited to another store, so the other forum flows never see these posts.
                var group = new ForumGroup { Name = "Posts by customer", LimitedToStores = true, CreatedOnUtc = now, UpdatedOnUtc = now };
                var forum = new Forum { ForumGroup = group, Name = "Posts by customer", CreatedOnUtc = now, UpdatedOnUtc = now };

                void AddPosts(Customer customer, int count)
                {
                    var topic = new ForumTopic { Forum = forum, Customer = customer, Subject = "Flow posts", TopicTypeId = (int)ForumTopicType.Normal, Published = true, CreatedOnUtc = now, UpdatedOnUtc = now };
                    for (var i = 0; i < count; i++)
                    {
                        setup.Add(new ForumPost { ForumTopic = topic, Customer = customer, Text = "Flow post", IPAddress = "", Published = true, CreatedOnUtc = now, UpdatedOnUtc = now });
                    }
                }

                AddPosts(posters["flow-poster-one@test.com"], 1);
                AddPosts(posters["flow-poster-three@test.com"], 3);
                AddPosts(posters["flow-poster-two@test.com"], 2);
                // Guests never show up, however much they post.
                AddPosts(guest, 4);
                setup.SaveChanges();

                setup.Add(new StoreMapping { EntityName = "ForumGroup", EntityId = group.Id, StoreId = OtherStoreId });
                setup.SaveChanges();
            }

            string[] Posters(int storeId, int minHitCount) => FacetUtility.GetCustomersByNumberOfPosts(Repo<ForumPost>(), Repo<StoreMapping>(), storeId, minHitCount)
                .ToList()
                .Select(x => x.Email)
                .Where(x => x.StartsWith("flow-poster-"))
                .ToArray();

            // Most posts first, each customer once.
            Assert.That(Posters(0, 1), Is.EqualTo(new[] { "flow-poster-three@test.com", "flow-poster-two@test.com", "flow-poster-one@test.com" }));
            Assert.That(Posters(0, 2), Is.EqualTo(new[] { "flow-poster-three@test.com", "flow-poster-two@test.com" }));
            Assert.That(Posters(OtherStoreId, 3), Is.EqualTo(new[] { "flow-poster-three@test.com" }));
            Assert.That(Posters(_shop.StoreId, 1), Is.Empty);
        }

        [Test]
        public void Customer_search_with_cart_lists_each_customer_once_by_latest_item()
        {
            Flow("CustomerService.SearchCustomers with a cart");
            var s = CreateServices();
            var now = DateTime.UtcNow;

            using (var setup = CreateContextWithHooks())
            {
                var customers = SeedCustomers(setup, SystemCustomerRoleNames.Registered, "flow-cart-two@test.com", "flow-cart-one@test.com", "flow-cart-wishlist@test.com");

                void AddItem(string email, ShoppingCartType type, int hoursAgo) => setup.Add(new ShoppingCartItem
                {
                    CustomerId = customers[email].Id, ProductId = _shop.TieredProductId, StoreId = _shop.StoreId, ShoppingCartType = type, Quantity = 1,
                    CreatedOnUtc = now.AddHours(-hoursAgo), UpdatedOnUtc = now
                });

                // "two" has the newest item and an older one; "one" sits between them. The wishlist is newest of all.
                AddItem("flow-cart-two@test.com", ShoppingCartType.ShoppingCart, 3);
                AddItem("flow-cart-two@test.com", ShoppingCartType.ShoppingCart, 1);
                AddItem("flow-cart-one@test.com", ShoppingCartType.ShoppingCart, 2);
                AddItem("flow-cart-wishlist@test.com", ShoppingCartType.Wishlist, 0);
                setup.SaveChanges();
            }

            var customerService = new CustomerService(Repo<Customer>(), Repo<CustomerRole>(), Repo<CustomerRoleMapping>(), Repo<GenericAttribute>(), Repo<RewardPointsHistory>(),
                Repo<ShoppingCartItem>(), s.GenericAttributes, new Lazy<RewardPointsSettings>(() => new RewardPointsSettings()), s.Common,
                new HttpContextAccessor { HttpContext = new DefaultHttpContext() }, Mock.Of<IUserAgent>(), new CustomerSettings(), new Lazy<IGdprTool>(Mock.Of<IGdprTool>));

            IPagedList<Customer> Search(ShoppingCartType? type, int pageIndex = 0, int pageSize = 50) => customerService.SearchCustomers(new CustomerSearchQuery
            {
                OnlyWithCart = true, CartType = type, Email = "flow-cart-", PageIndex = pageIndex, PageSize = pageSize
            });

            Assert.That(Search(ShoppingCartType.ShoppingCart).Select(x => x.Email), Is.EqualTo(new[] { "flow-cart-two@test.com", "flow-cart-one@test.com" }));
            Assert.That(Search(null).Select(x => x.Email), Is.EqualTo(new[] { "flow-cart-wishlist@test.com", "flow-cart-two@test.com", "flow-cart-one@test.com" }));

            var page = Search(ShoppingCartType.ShoppingCart, 1, 1);
            Assert.That(page.TotalCount, Is.EqualTo(2));
            Assert.That(page.Select(x => x.Email), Is.EqualTo(new[] { "flow-cart-one@test.com" }));
        }

        [Test]
        public void Lookups_by_name_ignore_case_in_the_database()
        {
            Flow("ThemeVariablesService and LanguageService lookups by a differently cased name");

            using (var setup = CreateContextWithHooks())
            {
                setup.AddRange(
                    new ThemeVariable { Theme = "FlowTheme", Name = "brand", Value = "#111111", StoreId = _shop.StoreId },
                    new ThemeVariable { Theme = "FlowThemeBlack", Name = "brand", Value = "#222222", StoreId = _shop.StoreId },
                    new ThemeVariable { Theme = "FlowTheme", Name = "brand", Value = "#333333", StoreId = _shop.StoreId + 1 });
                setup.SaveChanges();
            }

            var manifest = new ThemeManifest
            {
                Variables = new Dictionary<string, ThemeVariableInfo>
                {
                    ["brand"] = new ThemeVariableInfo { Name = "brand", DefaultValue = "#000000" },
                    ["accent"] = new ThemeVariableInfo { Name = "accent", DefaultValue = "#ffffff" }
                }
            };
            var registry = new Mock<IThemeRegistry>();
            registry.Setup(x => x.ThemeManifestExists(It.IsAny<string>())).Returns(true);
            registry.Setup(x => x.GetThemeManifest(It.IsAny<string>())).Returns(manifest);

            var themeVariables = Construct<ThemeVariablesService>(Repo<ThemeVariable>(), registry.Object, NullRequestCache.Instance);
            var vars = (IDictionary<string, object>)themeVariables.GetThemeVariables("flowTHEME", _shop.StoreId);
            Assert.That(vars["brand"], Is.EqualTo("#111111"));
            Assert.That(vars["accent"], Is.EqualTo("#ffffff"));

            var languages = Construct<LanguageService>(Repo<Language>());
            Assert.That(languages.GetLanguageByCulture("EN-us")?.Id, Is.EqualTo(_shop.LanguageId));
            Assert.That(languages.GetLanguageBySeoCode("EN")?.Id, Is.EqualTo(_shop.LanguageId));
        }

        [Test]
        public void Schedule_task_history_keeps_the_newest_entries_per_task()
        {
            Flow("ScheduleTaskService.DeleteHistoryEntries");
            // Whole seconds, so tied start times stay equal in SQL Server's datetime columns.
            var now = DateTime.UtcNow.Date.AddHours(DateTime.UtcNow.Hour);
            var ids = new Dictionary<string, int>();

            using (var setup = CreateContextWithHooks())
            {
                ScheduleTask AddTask(string name)
                {
                    var task = new ScheduleTask { Name = name, Type = "SmartStore.Flow." + name, CronExpression = "* * * * *", Enabled = true };
                    setup.Add(task);
                    setup.SaveChanges();
                    return task;
                }

                // One save per entry, so the ids follow the order of the calls.
                void AddEntry(string key, ScheduleTask task, DateTime startedOnUtc, bool isRunning = false)
                {
                    var entry = new ScheduleTaskHistory { ScheduleTaskId = task.Id, IsRunning = isRunning, MachineName = "flow", StartedOnUtc = startedOnUtc };
                    setup.Add(entry);
                    setup.SaveChanges();
                    ids[key] = entry.Id;
                }

                var many = AddTask("Many");
                // The running entry is the newest but neither counts toward nor is deleted by the limit.
                AddEntry("many-running", many, now, isRunning: true);
                AddEntry("many-newest", many, now.AddHours(-1));
                // Tied start times: the higher id counts as newer, so only "many-tie-second" fits the limit of two.
                AddEntry("many-tie-first", many, now.AddHours(-2));
                AddEntry("many-tie-second", many, now.AddHours(-2));
                AddEntry("many-oldest", many, now.AddHours(-3));

                // Exactly at the limit, so nothing goes.
                var two = AddTask("Two");
                AddEntry("two-newer", two, now.AddHours(-5));
                AddEntry("two-older", two, now.AddHours(-6));

                // Under the limit, but older than the maximum age; a running entry stays however old it is.
                var old = AddTask("Old");
                AddEntry("old-running", old, now.AddDays(-50), isRunning: true);
                AddEntry("old-expired", old, now.AddDays(-40));
            }

            var settings = new CommonSettings { MaxScheduleHistoryAgeInDays = 30, MaxNumberOfScheduleHistoryEntries = 2 };
            var taskService = Construct<ScheduleTaskService>(Repo<ScheduleTask>(), Repo<ScheduleTaskHistory>(), settings);

            var deleted = taskService.DeleteHistoryEntries();

            var seededIds = ids.Values.ToList();
            using var check = _db.CreateContext();
            var remaining = check.Set<ScheduleTaskHistory>()
                .Where(x => seededIds.Contains(x.Id))
                .Select(x => x.Id)
                .ToList();
            var expected = new[] { "many-running", "many-newest", "many-tie-second", "two-newer", "two-older", "old-running" };

            Assert.That(ids.Where(x => remaining.Contains(x.Value)).Select(x => x.Key), Is.EquivalentTo(expected));
            Assert.That(deleted, Is.EqualTo(3));
        }

        [Test]
        public void Schedule_task_history_last_entry_only_returns_the_newest_entry_per_task()
        {
            Flow("ScheduleTaskService.GetHistoryEntries(lastEntryOnly)");
            var now = DateTime.UtcNow.Date.AddHours(DateTime.UtcNow.Hour);
            var ids = new Dictionary<string, int>();
            var taskIds = new List<int>();

            using (var setup = CreateContextWithHooks())
            {
                ScheduleTask AddTask(string name)
                {
                    var task = new ScheduleTask { Name = name, Type = "SmartStore.Flow.Last" + name, CronExpression = "* * * * *", Enabled = true };
                    setup.Add(task);
                    setup.SaveChanges();
                    taskIds.Add(task.Id);
                    return task;
                }

                void AddEntry(string key, ScheduleTask task, DateTime startedOnUtc, bool isRunning = false)
                {
                    var entry = new ScheduleTaskHistory { ScheduleTaskId = task.Id, IsRunning = isRunning, MachineName = "flow", StartedOnUtc = startedOnUtc };
                    setup.Add(entry);
                    setup.SaveChanges();
                    ids[key] = entry.Id;
                }

                // Tied start times: the higher id counts as newer. The older entry was added last, so insertion order doesn't decide.
                var tied = AddTask("Tied");
                AddEntry("tied-first", tied, now.AddHours(-1));
                AddEntry("tied-second", tied, now.AddHours(-1));
                AddEntry("tied-older", tied, now.AddHours(-2));

                // The newest entry is still running, so filtering on finished entries drops the task instead of falling back.
                var running = AddTask("Running");
                AddEntry("running-older", running, now.AddHours(-3));
                AddEntry("running-newest", running, now, isRunning: true);
            }

            var taskService = Construct<ScheduleTaskService>(Repo<ScheduleTask>(), Repo<ScheduleTaskHistory>(), new CommonSettings());

            string[] Keys(IEnumerable<ScheduleTaskHistory> entries) => entries
                .Where(x => taskIds.Contains(x.ScheduleTaskId))
                .Select(x => ids.First(y => y.Value == x.Id).Key)
                .ToArray();

            Assert.That(Keys(taskService.GetHistoryEntries(0, int.MaxValue, 0, false, true)), Is.EqualTo(new[] { "running-newest", "tied-second" }));
            Assert.That(Keys(taskService.GetHistoryEntries(0, int.MaxValue, 0, false, true, false)), Is.EqualTo(new[] { "tied-second" }));
        }

        [Test]
        public void Slug_lookups_are_served_from_the_cache_until_a_slug_changes()
        {
            Flow("UrlRecordService.GetBySlug cache");
            var commands = new UrlRecordCommandCounter();
            var builder = new DbContextOptionsBuilder<SmartObjectContext>();
            _db.DataProvider.ConfigureDbContext(builder, _db.ConnectionString);
            builder.AddInterceptors(commands);
            using var ctx = new SmartObjectContext(builder.Options);

            var record = new UrlRecord { EntityId = _shop.CategoryId, EntityName = nameof(Category), Slug = "flow-shirts", LanguageId = 0, IsActive = true };
            ctx.Add(record);
            ctx.SaveChanges();

            var scopeAccessor = new CacheScopeAccessor();
            var cache = new MemoryCacheManager(new Core.Infrastructure.DependencyManagement.Work<ICacheScopeAccessor>(_ => scopeAccessor));
            var service = new UrlRecordService(cache, new EfRepository<UrlRecord>(ctx), new SeoSettings(), new PerformanceSettings());

            // The first lookup of a slug and of an unknown path query the database; repeating them does not.
            commands.Count = 0;
            Assert.That(service.GetBySlug("flow-shirts")?.EntityId, Is.EqualTo(_shop.CategoryId));
            Assert.That(service.GetBySlug("flow-tees"), Is.Null);
            Assert.That(commands.Count, Is.EqualTo(2));

            Assert.That(service.GetBySlug("flow-shirts")?.EntityId, Is.EqualTo(_shop.CategoryId));
            Assert.That(service.GetBySlug("flow-tees"), Is.Null);
            Assert.That(commands.Count, Is.EqualTo(2), "repeated slug lookups ran SQL");

            // An admin renames the slug: the old path no longer resolves and the new one, cached as unknown, does.
            var edited = service.GetUrlRecordById(record.Id);
            edited.Slug = "flow-tees";
            service.UpdateUrlRecord(edited);

            Assert.That(service.GetBySlug("flow-shirts"), Is.Null);
            Assert.That(service.GetBySlug("flow-tees")?.EntityId, Is.EqualTo(_shop.CategoryId));
        }

        private sealed class UrlRecordCommandCounter : DbCommandInterceptor
        {
            public int Count;

            public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
            {
                if (command.CommandText.Contains("UrlRecord", StringComparison.OrdinalIgnoreCase) && command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
                {
                    Count++;
                }

                return result;
            }
        }

        #endregion

        /// <summary>
        /// Creates a service whose constructor takes many services the flow does not use. Each parameter, or the value of
        /// a Lazy parameter, gets the matching object from <paramref name="services"/>, otherwise a mock for interfaces,
        /// a new instance for settings and null for anything else.
        /// </summary>
        private static T Construct<T>(params object[] services)
        {
            object Resolve(Type type)
            {
                var given = services.FirstOrDefault(type.IsInstanceOfType);
                if (given != null)
                    return given;
                if (type.IsInterface)
                    return ((Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(type))).Object;
                return type.GetConstructor(Type.EmptyTypes) != null ? Activator.CreateInstance(type) : null;
            }

            var args = typeof(T).GetConstructors().Single().GetParameters().Select(p =>
            {
                var type = p.ParameterType;
                if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(Lazy<>))
                    return Resolve(type);

                var valueType = type.GetGenericArguments()[0];
                var factory = System.Linq.Expressions.Expression.Lambda(
                    typeof(Func<>).MakeGenericType(valueType),
                    System.Linq.Expressions.Expression.Constant(Resolve(valueType), valueType)).Compile();
                return Activator.CreateInstance(type, factory);
            });

            return (T)Activator.CreateInstance(typeof(T), args.ToArray());
        }

        #endregion

        /// <summary>
        /// Resolves the services that extension methods such as GetCartItems and GetAttribute take from the engine.
        /// </summary>
        private sealed class ServiceEngine : IEngine
        {
            private readonly Dictionary<Type, object> _services;

            public ServiceEngine(Dictionary<Type, object> services) => _services = services;

            public Core.Infrastructure.DependencyManagement.ContainerManager ContainerManager => null;

            public bool IsFullyInitialized { get; set; } = true;

            public void Initialize(Microsoft.Extensions.DependencyInjection.IServiceCollection services = null)
            {
            }

            public T Resolve<T>(string name = null) where T : class => (T)Resolve(typeof(T), name);

            public object Resolve(Type type, string name = null)
                => _services.TryGetValue(type, out var service)
                    ? service
                    : throw new InvalidOperationException($"The integration tests do not provide {type.Name} through the engine.");

            public T[] ResolveAll<T>() => _services.Values.OfType<T>().ToArray();
        }
    }
}
