using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;
using Moq;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Events;
using SmartStore.Services.Common;
using SmartStore.Services.Configuration;
using SmartStore.Services.Customers;
using SmartStore.Services.Helpers;
using SmartStore.Tests;

namespace SmartStore.Services.Tests.Helpers
{
    [TestFixture]
    public class DateTimeHelperTests : ServiceTest
    {
        IRepository<Customer> _customerRepo;
        IRepository<CustomerRole> _customerRoleRepo;
        IRepository<CustomerRoleMapping> _customerRoleMappingRepo;
        IRepository<GenericAttribute> _genericAttributeRepo;
        IRepository<RewardPointsHistory> _rewardPointsHistoryRepo;
        IRepository<ShoppingCartItem> _shoppingCartItemRepo;
        IGenericAttributeService _genericAttributeService;
        IEventPublisher _eventPublisher;
        IWorkContext _workContext;
        IStoreContext _storeContext;
        ISettingService _settingService;
        ICustomerService _customerService;
        ICommonServices _services;
        DateTimeSettings _dateTimeSettings;
        Lazy<RewardPointsSettings> _rewardPointsSettings;
        IDateTimeHelper _dateTimeHelper;
        Store _store;
        IUserAgent _userAgent;
        Lazy<IGdprTool> _gdprTool;

        [SetUp]
        public new void SetUp()
        {
            _settingService = new Mock<ISettingService>().Object;
            _workContext = new Mock<IWorkContext>().Object;

            _store = new Store { Id = 1 };
            _storeContext = new Mock<IStoreContext>().Object;
            Mock.Get(_storeContext).Setup(x => x.CurrentStore).Returns(_store);

            _dateTimeSettings = new DateTimeSettings
            {
                AllowCustomersToSetTimeZone = false,
                DefaultStoreTimeZoneId = ""
            };

            _rewardPointsSettings = new Lazy<RewardPointsSettings>(() => new RewardPointsSettings
            {
                Enabled = false
            });

            var customer1 = new Customer
            {
                Id = 1,
                TimeZoneId = "Russian Standard Time"    // (GMT+03:00) Moscow, St. Petersburg, Volgograd
            };

            _customerRepo = new Mock<IRepository<Customer>>().Object;
            Mock.Get(_customerRepo).Setup(x => x.Table).Returns(new List<Customer> { customer1 }.AsQueryable());

            _customerRoleRepo = new Mock<IRepository<CustomerRole>>().Object;
            _customerRoleMappingRepo = new Mock<IRepository<CustomerRoleMapping>>().Object;
            _genericAttributeRepo = new Mock<IRepository<GenericAttribute>>().Object;
            _rewardPointsHistoryRepo = new Mock<IRepository<RewardPointsHistory>>().Object;
            _shoppingCartItemRepo = new Mock<IRepository<ShoppingCartItem>>().Object;
            _userAgent = new Mock<IUserAgent>().Object;
            _genericAttributeService = new Mock<IGenericAttributeService>().Object;
            _gdprTool = new Mock<Lazy<IGdprTool>>().Object;

            _eventPublisher = new Mock<IEventPublisher>().Object;
            Mock.Get(_eventPublisher).Setup(x => x.Publish(It.IsAny<object>()));

            _services = new Mock<ICommonServices>().Object;
            Mock.Get(_services).Setup(x => x.StoreContext).Returns(_storeContext);
            Mock.Get(_services).Setup(x => x.RequestCache).Returns(NullRequestCache.Instance);
            Mock.Get(_services).Setup(x => x.Cache).Returns(NullCache.Instance);
            Mock.Get(_services).Setup(x => x.EventPublisher).Returns(_eventPublisher);

            _customerService = new CustomerService(
                _customerRepo,
                _customerRoleRepo,
                _customerRoleMappingRepo,
                _genericAttributeRepo,
                _rewardPointsHistoryRepo,
                _shoppingCartItemRepo,
                _genericAttributeService,
                _rewardPointsSettings,
                _services,
                new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
                _userAgent,
                new CustomerSettings(),
                _gdprTool);

            _dateTimeHelper = new DateTimeHelper(_workContext, _settingService, _dateTimeSettings, _customerService);
        }

        [Test]
        public void Can_find_systemTimeZone_by_id()
        {
            var timeZones = _dateTimeHelper.FindTimeZoneById("E. Europe Standard Time");
            timeZones.ShouldNotBeNull();
            timeZones.Id.ShouldEqual("E. Europe Standard Time");
        }

        [Test]
        public void Can_get_all_systemTimeZones()
        {
            var systemTimeZones = _dateTimeHelper.GetSystemTimeZones();
            systemTimeZones.ShouldNotBeNull();
            (systemTimeZones.Count > 0).ShouldBeTrue();
        }

        [Test]
        public void Can_get_customer_timeZone_with_customTimeZones_enabled()
        {
            _dateTimeSettings.AllowCustomersToSetTimeZone = true;
            _dateTimeSettings.DefaultStoreTimeZoneId = "E. Europe Standard Time"; // (GMT+02:00) Minsk;

            var customer = _customerService.GetCustomerById(1);

            var timeZone = _dateTimeHelper.GetCustomerTimeZone(customer);
            timeZone.ShouldNotBeNull();
            timeZone.Id.ShouldEqual("Russian Standard Time");
        }

        [Test]
        public void Can_get_customer_timeZone_with_customTimeZones_disabled()
        {
            _dateTimeSettings.AllowCustomersToSetTimeZone = false;
            _dateTimeSettings.DefaultStoreTimeZoneId = "E. Europe Standard Time"; //(GMT+02:00) Minsk;

            var customer = _customerService.GetCustomerById(1);

            var timeZone = _dateTimeHelper.GetCustomerTimeZone(customer);
            timeZone.ShouldNotBeNull();
            timeZone.Id.ShouldEqual("E. Europe Standard Time");
        }

        [Test]
        public void Can_convert_dateTime_to_userTime()
        {
            var sourceDateTime = TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time"); // (GMT+01:00) Berlin;
            sourceDateTime.ShouldNotBeNull();

            var destinationDateTime = TimeZoneInfo.FindSystemTimeZoneById("GTB Standard Time"); // (GMT+02:00) Istanbul;
            destinationDateTime.ShouldNotBeNull();

            // Berlin > Istanbul
            _dateTimeHelper
                .ConvertToUserTime(new DateTime(2015, 06, 1, 0, 0, 0), sourceDateTime, destinationDateTime)
                .ShouldEqual(new DateTime(2015, 06, 1, 1, 0, 0));

            // UTC > Istanbul (summer)
            _dateTimeHelper
                .ConvertToUserTime(new DateTime(2015, 06, 1, 0, 0, 0), TimeZoneInfo.Utc, destinationDateTime)
                .ShouldEqual(new DateTime(2015, 06, 1, 3, 0, 0));

            // UTC > Istanbul (winter)
            _dateTimeHelper
                .ConvertToUserTime(new DateTime(2015, 01, 01, 0, 0, 0), TimeZoneInfo.Utc, destinationDateTime)
                .ShouldEqual(new DateTime(2015, 01, 1, 2, 0, 0));
        }

        [Test]
        public void Can_convert_dateTime_to_utc_dateTime()
        {
            var sourceDateTime = TimeZoneInfo.FindSystemTimeZoneById("E. Europe Standard Time"); //(GMT+02:00) Minsk;
            sourceDateTime.ShouldNotBeNull();

            //summer time
            var dateTime1 = new DateTime(2010, 06, 01, 0, 0, 0);
            var convertedDateTime1 = _dateTimeHelper.ConvertToUtcTime(dateTime1, sourceDateTime);
            convertedDateTime1.ShouldEqual(new DateTime(2010, 05, 31, 21, 0, 0));

            //winter time
            var dateTime2 = new DateTime(2010, 01, 01, 0, 0, 0);
            var convertedDateTime2 = _dateTimeHelper.ConvertToUtcTime(dateTime2, sourceDateTime);
            convertedDateTime2.ShouldEqual(new DateTime(2009, 12, 31, 22, 0, 0));
        }
    }
}
