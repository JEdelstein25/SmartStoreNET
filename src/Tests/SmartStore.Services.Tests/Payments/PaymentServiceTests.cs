using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Moq;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Payments;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Infrastructure;
using SmartStore.Services.Cart.Rules;
using SmartStore.Services.Localization;
using SmartStore.Services.Payments;
using SmartStore.Services.Stores;
using SmartStore.Tests;

namespace SmartStore.Services.Tests.Payments
{
    [TestFixture]
    public class PaymentServiceTests : ServiceTest
    {
        IRepository<PaymentMethod> _paymentMethodRepository;
        IRepository<StoreMapping> _storeMappingRepository;
        IStoreMappingService _storeMappingService;
        PaymentSettings _paymentSettings;
        ICartRuleProvider _cartRuleProvider;
        IPaymentService _paymentService;
        ICommonServices _services;
        ITypeFinder _typeFinder;

        [SetUp]
        public new void SetUp()
        {
            _paymentSettings = new PaymentSettings();
            _paymentSettings.ActivePaymentMethodSystemNames = new List<string>();
            _paymentSettings.ActivePaymentMethodSystemNames.Add("Payments.TestMethod");

            _storeMappingRepository = new Mock<IRepository<StoreMapping>>().Object;
            _storeMappingService = new Mock<IStoreMappingService>().Object;
            _cartRuleProvider = new Mock<ICartRuleProvider>().Object;

            _services = new Mock<ICommonServices>().Object;
            Mock.Get(_services).Setup(x => x.RequestCache).Returns(NullRequestCache.Instance);

            var paymentMethods = new List<PaymentMethod> { new PaymentMethod { PaymentMethodSystemName = "Payments.TestMethod" } };

            _paymentMethodRepository = new Mock<IRepository<PaymentMethod>>().Object;
            Mock.Get(_paymentMethodRepository).Setup(x => x.TableUntracked).Returns(paymentMethods.AsQueryable());

            _typeFinder = new Mock<ITypeFinder>().Object;
            Mock.Get(_typeFinder).Setup(x => x.FindClassesOfType(It.IsAny<Type>(), It.IsAny<IEnumerable<Assembly>>(), It.IsAny<bool>())).Returns(Enumerable.Empty<Type>());

            var localizationService = new Mock<ILocalizationService>().Object;
            Mock.Get(localizationService).Setup(ls => ls.GetResource(It.IsAny<string>())).Returns("NotSupported");

            _paymentService = new PaymentService(_paymentMethodRepository, _storeMappingRepository, _storeMappingService, _paymentSettings, _cartRuleProvider,
                this.ProviderManager, _services, _typeFinder);
        }

        [Test]
        public void Can_load_paymentMethod_by_systemKeyword()
        {
            var srcm = _paymentService.LoadPaymentMethodBySystemName("Payments.TestMethod");
            srcm.ShouldNotBeNull();
        }

        [Test]
        public void Can_load_active_paymentMethods()
        {
            var srcm = _paymentService.LoadActivePaymentMethods();
            srcm.ShouldNotBeNull();
            srcm.Any().ShouldBeTrue();
        }

        [Test]
        public void Can_get_masked_credit_card_number()
        {
            _paymentService.GetMaskedCreditCardNumber("").ShouldEqual("");
            _paymentService.GetMaskedCreditCardNumber("123").ShouldEqual("123");
            _paymentService.GetMaskedCreditCardNumber("1234567890123456").ShouldEqual("************3456");
        }
    }
}
