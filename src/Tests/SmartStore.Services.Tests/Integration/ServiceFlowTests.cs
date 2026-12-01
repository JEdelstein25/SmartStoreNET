using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Discounts;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Payments;
using SmartStore.Core.Domain.Security;
using SmartStore.Core.Domain.Shipping;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Domain.Tax;
using SmartStore.Core.Events;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Logging;
using SmartStore.Core.Security;
using SmartStore.Core.Plugins;
using SmartStore.Core.Search.Facets;
using SmartStore.Data;
using SmartStore.Data.Tests;
using SmartStore.Rules;
using SmartStore.Rules.Domain;
using SmartStore.Rules.Filters;
using SmartStore.Services.Affiliates;
using SmartStore.Services.Cart.Rules;
using SmartStore.Services.Catalog;
using SmartStore.Services.Common;
using SmartStore.Services.Configuration;
using SmartStore.Services.Customers;
using SmartStore.Services.Directory;
using SmartStore.Services.Discounts;
using SmartStore.Services.Helpers;
using SmartStore.Services.Hooks;
using SmartStore.Services.Localization;
using SmartStore.Services.Media;
using SmartStore.Services.Messages;
using SmartStore.Services.Orders;
using SmartStore.Services.Payments;
using SmartStore.Services.Search;
using SmartStore.Services.Security;
using SmartStore.Services.Shipping;
using SmartStore.Services.Stores;
using SmartStore.Services.Tax;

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
            _ctx = _db.CreateContext();

            // The shop sets the audit dates of new orders, cart items and so on with this hook. Without it they stay
            // at 0001-01-01, which PostgreSQL stores but SQL Server's datetime columns reject.
            _ctx.DbHookHandler = new DefaultDbHookHandler(new[]
            {
                new Lazy<IDbSaveHook, HookMetadata>(() => new AuditableHook(), HookMetadata.Create<AuditableHook, ObjectContextBase>(typeof(IAuditable), true))
            });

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
