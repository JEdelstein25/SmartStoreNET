using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;
using Moq;
using SmartStore.Core;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Discounts;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Domain.Tax;
using SmartStore.Services.Catalog;
using SmartStore.Services.Discounts;
using SmartStore.Services.Media;
using SmartStore.Services.Tax;
using SmartStore.Tests;

namespace SmartStore.Services.Tests.Catalog
{
    [TestFixture]
    public class PriceCalculationServiceTests : ServiceTest
    {
        IStoreContext _storeContext;
        IWorkContext _workContext;
        IDiscountService _discountService;
        ICategoryService _categoryService;
        IManufacturerService _manufacturerService;
        IProductAttributeParser _productAttributeParser;
        IProductService _productService;
        IProductAttributeService _productAttributeService;
        IPriceCalculationService _priceCalcService;
        IDownloadService _downloadService;
        ICommonServices _services;
        IHttpContextAccessor _httpContextAccessor;
        ITaxService _taxService;
        CatalogSettings _catalogSettings;
        TaxSettings _taxSettings;
        Store _store;
        Currency _currency;

        [SetUp]
        public new void SetUp()
        {
            _store = new Store { Id = 1 };
            _storeContext = new Mock<IStoreContext>().Object;
            Mock.Get(_storeContext).Setup(x => x.CurrentStore).Returns(_store);

            _currency = new Currency { Id = 1 };
            _workContext = new Mock<IWorkContext>().Object;
            Mock.Get(_workContext).Setup(x => x.WorkingCurrency).Returns(_currency);

            _services = new Mock<ICommonServices>().Object;
            Mock.Get(_services).Setup(x => x.StoreContext).Returns(_storeContext);
            Mock.Get(_services).Setup(x => x.WorkContext).Returns(_workContext);

            _discountService = new Mock<IDiscountService>().Object;

            _categoryService = new Mock<ICategoryService>().Object;
            _manufacturerService = new Mock<IManufacturerService>().Object;

            _productAttributeParser = new Mock<IProductAttributeParser>().Object;
            _productService = new Mock<IProductService>().Object;
            _productAttributeService = new Mock<IProductAttributeService>().Object;

            _downloadService = new Mock<IDownloadService>().Object;
            _httpContextAccessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
            _taxService = new Mock<ITaxService>().Object;

            _catalogSettings = new CatalogSettings();
            _taxSettings = new TaxSettings();

            _priceCalcService = new PriceCalculationService(_discountService, _categoryService, _manufacturerService, _productAttributeParser, _productService,
                _catalogSettings, _productAttributeService, _downloadService, _services, _httpContextAccessor, _taxService, _taxSettings);
        }

        [Test]
        public void Can_get_final_product_price()
        {
            var product = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                CustomerEntersPrice = false,
                Published = true,
            };

            //customer
            Customer customer = null;

            _priceCalcService.GetFinalPrice(product, customer, 0, false, 1).ShouldEqual(12.34M);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 2).ShouldEqual(12.34M);
        }

        [Test]
        public void Can_get_final_product_price_with_tier_prices()
        {
            var product = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                CustomerEntersPrice = false,
                Published = true,
            };

            //add tier prices
            product.TierPrices.Add(new TierPrice
            {
                Price = 10,
                Quantity = 2,
                Product = product,
                CalculationMethod = TierPriceCalculationMethod.Fixed
            });
            product.TierPrices.Add(new TierPrice
            {
                Price = 8,
                Quantity = 5,
                Product = product,
                CalculationMethod = TierPriceCalculationMethod.Fixed
            });

            product.TierPrices.Add(new TierPrice
            {
                Price = 1,
                Quantity = 10,
                Product = product,
                CalculationMethod = TierPriceCalculationMethod.Adjustment
            });

            product.TierPrices.Add(new TierPrice
            {
                Price = 50,
                Quantity = 20,
                Product = product,
                CalculationMethod = TierPriceCalculationMethod.Percental
            });

            // set HasTierPrices property
            product.HasTierPrices = true;

            // customer
            Customer customer = null;

            _priceCalcService.GetFinalPrice(product, customer, 0, false, 1, isTierPrice: true).ShouldEqual(12.34M);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 2, isTierPrice: true).ShouldEqual(10);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 3, isTierPrice: true).ShouldEqual(10);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 5, isTierPrice: true).ShouldEqual(8);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 10, isTierPrice: true).ShouldEqual(11.34M);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 20, isTierPrice: true).ShouldEqual(6.17M);
        }

        [Test]
        public void Can_get_final_product_price_with_tier_prices_by_customerRole()
        {
            var product = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                CustomerEntersPrice = false,
                Published = true,
            };

            var customerRole1 = new CustomerRole
            {
                Id = 1,
                Name = "Some role 1",
                Active = true,
            };
            var customerRole2 = new CustomerRole
            {
                Id = 2,
                Name = "Some role 2",
                Active = true,
            };

            product.TierPrices.Add(new TierPrice
            {
                Price = 10,
                Quantity = 2,
                Product = product,
                CustomerRole = customerRole1,
                CalculationMethod = TierPriceCalculationMethod.Fixed
            });
            product.TierPrices.Add(new TierPrice
            {
                Price = 9,
                Quantity = 2,
                Product = product,
                CustomerRole = customerRole2,
                CalculationMethod = TierPriceCalculationMethod.Fixed
            });
            product.TierPrices.Add(new TierPrice
            {
                Price = 8,
                Quantity = 5,
                Product = product,
                CustomerRole = customerRole1,
                CalculationMethod = TierPriceCalculationMethod.Fixed
            });
            product.TierPrices.Add(new TierPrice
            {
                Price = 5,
                Quantity = 10,
                Product = product,
                CustomerRole = customerRole2,
                CalculationMethod = TierPriceCalculationMethod.Fixed
            });
            product.HasTierPrices = true;


            var customer = new Customer();
            customer.CustomerRoleMappings.Add(new CustomerRoleMapping
            {
                CustomerId = customer.Id,
                CustomerRoleId = customerRole1.Id,
                CustomerRole = customerRole1
            });

            _priceCalcService.GetFinalPrice(product, customer, 0, false, 1, isTierPrice: true).ShouldEqual(12.34M);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 2, isTierPrice: true).ShouldEqual(10);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 3, isTierPrice: true).ShouldEqual(10);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 5, isTierPrice: true).ShouldEqual(8);
            _priceCalcService.GetFinalPrice(product, customer, 0, false, 10, isTierPrice: true).ShouldEqual(8);
        }

        [Test]
        public void Can_get_final_product_price_with_additionalFee()
        {
            var product = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                CustomerEntersPrice = false,
                Published = true,
            };

            //customer
            Customer customer = null;

            _priceCalcService.GetFinalPrice(product, customer, 5, false, 1).ShouldEqual(17.34M);
        }

        [Test]
        public void Can_get_final_product_price_with_discount()
        {
            var product = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                CustomerEntersPrice = false,
                Published = true,
            };

            //customer
            Customer customer = null;

            //discounts
            var discount1 = new Discount()
            {
                Id = 1,
                Name = "Discount 1",
                DiscountType = DiscountType.AssignedToSkus,
                DiscountAmount = 3,
                DiscountLimitation = DiscountLimitationType.Unlimited
            };
            discount1.AppliedToProducts.Add(product);
            product.AppliedDiscounts.Add(discount1);
            //set HasDiscountsApplied property
            product.HasDiscountsApplied = true;
            Mock.Get(_discountService).Setup(ds => ds.IsDiscountValid(discount1, customer)).Returns(true);
            Mock.Get(_discountService).Setup(ds => ds.GetAllDiscounts(DiscountType.AssignedToCategories)).Returns(new List<Discount>());
            Mock.Get(_discountService).Setup(ds => ds.GetAllDiscounts(DiscountType.AssignedToManufacturers)).Returns(new List<Discount>());

            _priceCalcService.GetFinalPrice(product, customer, 0, true, 1).ShouldEqual(9.34M);
        }

        [Test]
        public void Can_get_final_product_price_with_special_price()
        {
            var product = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                SpecialPrice = 10.01M,
                SpecialPriceStartDateTimeUtc = DateTime.UtcNow.AddDays(-1),
                SpecialPriceEndDateTimeUtc = DateTime.UtcNow.AddDays(1),
                CustomerEntersPrice = false,
                Published = true,
            };

            Mock.Get(_discountService).Setup(ds => ds.GetAllDiscounts(DiscountType.AssignedToCategories)).Returns(new List<Discount>());
            Mock.Get(_discountService).Setup(ds => ds.GetAllDiscounts(DiscountType.AssignedToManufacturers)).Returns(new List<Discount>());

            //customer
            Customer customer = null;
            //valid dates
            _priceCalcService.GetFinalPrice(product, customer, 0, true, 1).ShouldEqual(10.01M);

            //invalid date
            product.SpecialPriceStartDateTimeUtc = DateTime.UtcNow.AddDays(1);
            _priceCalcService.GetFinalPrice(product, customer, 0, true, 1).ShouldEqual(12.34M);

            //no dates
            product.SpecialPriceStartDateTimeUtc = null;
            product.SpecialPriceEndDateTimeUtc = null;
            _priceCalcService.GetFinalPrice(product, customer, 0, true, 1).ShouldEqual(10.01M);
        }

        [Test]
        public void Can_get_final_product_price_with_variant_combination_price()
        {
            var product = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 9.99M,
                CustomerEntersPrice = false,
                Published = true,
            };

            var combination = new ProductVariantAttributeCombination
            {
                Id = 1,
                Price = 18.90M,
                ProductId = 1
            };

            product.MergeWithCombination(combination);

            Mock.Get(_discountService).Setup(ds => ds.GetAllDiscounts(DiscountType.AssignedToCategories)).Returns(new List<Discount>());
            Mock.Get(_discountService).Setup(ds => ds.GetAllDiscounts(DiscountType.AssignedToManufacturers)).Returns(new List<Discount>());

            _priceCalcService.GetFinalPrice(product, null, 0, true, 1).ShouldEqual(18.90M);
        }

        [Test]
        public void Can_get_product_discount()
        {
            var product = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                CustomerEntersPrice = false,
                Published = true,
            };

            //customer
            Customer customer = null;

            //discounts
            var discount1 = new Discount()
            {
                Id = 1,
                Name = "Discount 1",
                DiscountType = DiscountType.AssignedToSkus,
                DiscountAmount = 3,
                DiscountLimitation = DiscountLimitationType.Unlimited
            };
            discount1.AppliedToProducts.Add(product);
            product.AppliedDiscounts.Add(discount1);
            //set HasDiscountsApplied property
            product.HasDiscountsApplied = true;
            Mock.Get(_discountService).Setup(ds => ds.IsDiscountValid(discount1, customer)).Returns(true);
            Mock.Get(_discountService).Setup(ds => ds.GetAllDiscounts(DiscountType.AssignedToCategories)).Returns(new List<Discount>());
            Mock.Get(_discountService).Setup(ds => ds.GetAllDiscounts(DiscountType.AssignedToManufacturers)).Returns(new List<Discount>());

            var discount2 = new Discount()
            {
                Id = 2,
                Name = "Discount 2",
                DiscountType = DiscountType.AssignedToSkus,
                DiscountAmount = 4,
                DiscountLimitation = DiscountLimitationType.Unlimited
            };
            discount2.AppliedToProducts.Add(product);
            product.AppliedDiscounts.Add(discount2);
            Mock.Get(_discountService).Setup(ds => ds.IsDiscountValid(discount2, customer)).Returns(true);

            var discount3 = new Discount()
            {
                Id = 3,
                Name = "Discount 3",
                DiscountType = DiscountType.AssignedToOrderSubTotal,
                DiscountAmount = 5,
                DiscountLimitation = DiscountLimitationType.Unlimited,
                RequiresCouponCode = true,
                CouponCode = "SECRET CODE"
            };
            discount3.AppliedToProducts.Add(product);
            product.AppliedDiscounts.Add(discount3);
            //discount is not valid
            Mock.Get(_discountService).Setup(ds => ds.IsDiscountValid(discount3, customer)).Returns(false);


            Discount appliedDiscount;
            _priceCalcService.GetDiscountAmount(product, customer, 0, 1, out appliedDiscount).ShouldEqual(4);
            appliedDiscount.ShouldNotBeNull();
            appliedDiscount.ShouldEqual(discount2);
        }

        [Test]
        public void Ensure_discount_is_not_applied_to_products_with_prices_entered_by_customer()
        {
            var product = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                CustomerEntersPrice = true,
                Published = true,
            };

            //customer
            Customer customer = null;

            //discounts
            var discount1 = new Discount()
            {
                Id = 1,
                Name = "Discount 1",
                DiscountType = DiscountType.AssignedToSkus,
                DiscountAmount = 3,
                DiscountLimitation = DiscountLimitationType.Unlimited
            };
            discount1.AppliedToProducts.Add(product);
            product.AppliedDiscounts.Add(discount1);
            Mock.Get(_discountService).Setup(ds => ds.IsDiscountValid(discount1, customer)).Returns(true);

            Discount appliedDiscount;
            _priceCalcService.GetDiscountAmount(product, customer, 0, 1, out appliedDiscount).ShouldEqual(0);
            appliedDiscount.ShouldBeNull();
        }

        [Test]
        public void Can_get_shopping_cart_item_unitPrice()
        {
            //customer
            var customer = new Customer();

            //shopping cart
            var product1 = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                CustomerEntersPrice = false,
                Published = true,
            };
            var sci1 = new ShoppingCartItem()
            {
                Customer = customer,
                CustomerId = customer.Id,
                Product = product1,
                ProductId = product1.Id,
                Quantity = 2,
            };

            var item = new OrganizedShoppingCartItem(sci1);

            _priceCalcService.GetUnitPrice(item, false).ShouldEqual(12.34);
        }

        [Test]
        public void Can_get_shopping_cart_item_subTotal()
        {
            //customer
            var customer = new Customer();

            //shopping cart
            var product1 = new Product
            {
                Id = 1,
                Name = "Product name 1",
                Price = 12.34M,
                CustomerEntersPrice = false,
                Published = true,
            };
            var sci1 = new ShoppingCartItem()
            {
                Customer = customer,
                CustomerId = customer.Id,
                Product = product1,
                ProductId = product1.Id,
                Quantity = 2,
            };

            var item = new OrganizedShoppingCartItem(sci1);

            _priceCalcService.GetSubTotal(item, false).ShouldEqual(24.68);
        }
    }
}
