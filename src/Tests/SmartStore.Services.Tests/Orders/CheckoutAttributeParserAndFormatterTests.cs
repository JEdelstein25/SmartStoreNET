using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Moq;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Events;
using SmartStore.Services.Orders;
using SmartStore.Tests;

namespace SmartStore.Services.Tests.Orders
{
    [TestFixture]
    public class CheckoutAttributeParserAndFormatterTests : ServiceTest
    {
        IRepository<CheckoutAttribute> _checkoutAttributeRepo;
        IRepository<CheckoutAttributeValue> _checkoutAttributeValueRepo;
        IRepository<StoreMapping> _storeMappingRepo;
        IEventPublisher _eventPublisher;
        ICheckoutAttributeService _checkoutAttributeService;
        ICheckoutAttributeParser _checkoutAttributeParser;

        //IWorkContext _workContext;
        //ICurrencyService _currencyService;
        //ITaxService _taxService;
        //IPriceFormatter _priceFormatter;
        //IDownloadService _downloadService;
        //IWebHelper _webHelper;
        //ICheckoutAttributeFormatter _checkoutAttributeFormatter;

        CheckoutAttribute ca1, ca2, ca3;
        CheckoutAttributeValue cav1_1, cav1_2, cav2_1, cav2_2;

        [SetUp]
        public new void SetUp()
        {
            #region Test data

            //color (dropdownlist)
            ca1 = new CheckoutAttribute
            {
                Id = 1,
                Name = "Color",
                TextPrompt = "Select color:",
                IsRequired = true,
                AttributeControlType = AttributeControlType.DropdownList,
                DisplayOrder = 1,
            };
            cav1_1 = new CheckoutAttributeValue
            {
                Id = 11,
                Name = "Green",
                DisplayOrder = 1,
                CheckoutAttribute = ca1,
                CheckoutAttributeId = ca1.Id,
            };
            cav1_2 = new CheckoutAttributeValue
            {
                Id = 12,
                Name = "Red",
                DisplayOrder = 2,
                CheckoutAttribute = ca1,
                CheckoutAttributeId = ca1.Id,
            };
            ca1.CheckoutAttributeValues.Add(cav1_1);
            ca1.CheckoutAttributeValues.Add(cav1_2);

            //custom option (checkboxes)
            ca2 = new CheckoutAttribute
            {
                Id = 2,
                Name = "Custom option",
                TextPrompt = "Select custom option:",
                IsRequired = true,
                AttributeControlType = AttributeControlType.Checkboxes,
                DisplayOrder = 2,
            };
            cav2_1 = new CheckoutAttributeValue
            {
                Id = 21,
                Name = "Option 1",
                DisplayOrder = 1,
                CheckoutAttribute = ca2,
                CheckoutAttributeId = ca2.Id,
            };
            cav2_2 = new CheckoutAttributeValue
            {
                Id = 22,
                Name = "Option 2",
                DisplayOrder = 2,
                CheckoutAttribute = ca2,
                CheckoutAttributeId = ca2.Id,
            };
            ca2.CheckoutAttributeValues.Add(cav2_1);
            ca2.CheckoutAttributeValues.Add(cav2_2);

            //custom text
            ca3 = new CheckoutAttribute
            {
                Id = 3,
                Name = "Custom text",
                TextPrompt = "Enter custom text:",
                IsRequired = true,
                AttributeControlType = AttributeControlType.MultilineTextbox,
                DisplayOrder = 3,
            };


            #endregion

            _checkoutAttributeRepo = new Mock<IRepository<CheckoutAttribute>>().Object;
            Mock.Get(_checkoutAttributeRepo).Setup(x => x.Table).Returns(new List<CheckoutAttribute>() { ca1, ca2, ca3 }.AsQueryable());
            Mock.Get(_checkoutAttributeRepo).Setup(x => x.GetById(ca1.Id)).Returns(ca1);
            Mock.Get(_checkoutAttributeRepo).Setup(x => x.GetById(ca2.Id)).Returns(ca2);
            Mock.Get(_checkoutAttributeRepo).Setup(x => x.GetById(ca3.Id)).Returns(ca3);

            _checkoutAttributeValueRepo = new Mock<IRepository<CheckoutAttributeValue>>().Object;
            Mock.Get(_checkoutAttributeValueRepo).Setup(x => x.Table).Returns(new List<CheckoutAttributeValue>() { cav1_1, cav1_2, cav2_1, cav2_2 }.AsQueryable());
            Mock.Get(_checkoutAttributeValueRepo).Setup(x => x.GetById(cav1_1.Id)).Returns(cav1_1);
            Mock.Get(_checkoutAttributeValueRepo).Setup(x => x.GetById(cav1_2.Id)).Returns(cav1_2);
            Mock.Get(_checkoutAttributeValueRepo).Setup(x => x.GetById(cav2_1.Id)).Returns(cav2_1);
            Mock.Get(_checkoutAttributeValueRepo).Setup(x => x.GetById(cav2_2.Id)).Returns(cav2_2);

            _storeMappingRepo = new Mock<IRepository<StoreMapping>>().Object;

            var cacheManager = new NullCache();

            _eventPublisher = new Mock<IEventPublisher>().Object;
            Mock.Get(_eventPublisher).Setup(x => x.Publish(It.IsAny<object>()));

            _checkoutAttributeService = new CheckoutAttributeService(
                _checkoutAttributeRepo,
                _checkoutAttributeValueRepo,
                _storeMappingRepo,
                _eventPublisher);

            _checkoutAttributeParser = new CheckoutAttributeParser(_checkoutAttributeService);



            //var workingLanguage = new Language();
            //_workContext = new Mock<IWorkContext>().Object;
            //Mock.Get(_workContext).Setup(x => x.WorkingLanguage).Returns(workingLanguage);
            //_currencyService = new Mock<ICurrencyService>().Object;
            //_taxService = new Mock<ITaxService>().Object;
            //_priceFormatter = new Mock<IPriceFormatter>().Object;
            //_downloadService = new Mock<IDownloadService>().Object;
            //_webHelper = new Mock<IWebHelper>().Object;

            //_checkoutAttributeFormatter = new CheckoutAttributeFormatter(_workContext,
            //    _checkoutAttributeService,
            //    _checkoutAttributeParser,
            //    _currencyService,
            //    _taxService,
            //    _priceFormatter,
            //    _downloadService,
            //    _webHelper);
        }

        [Test]
        public void Can_add_and_parse_checkoutAttributes()
        {
            string attributes = "";
            //color: green
            attributes = _checkoutAttributeParser.AddCheckoutAttribute(attributes, ca1, cav1_1.Id.ToString());
            //custom option: option 1, option 2
            attributes = _checkoutAttributeParser.AddCheckoutAttribute(attributes, ca2, cav2_1.Id.ToString());
            attributes = _checkoutAttributeParser.AddCheckoutAttribute(attributes, ca2, cav2_2.Id.ToString());
            //custom text
            attributes = _checkoutAttributeParser.AddCheckoutAttribute(attributes, ca3, "Some custom text goes here");

            var parsed_pvaValues = _checkoutAttributeParser.ParseCheckoutAttributeValues(attributes);
            parsed_pvaValues.Contains(cav1_1).ShouldEqual(true);
            parsed_pvaValues.Contains(cav1_2).ShouldEqual(false);
            parsed_pvaValues.Contains(cav2_1).ShouldEqual(true);
            parsed_pvaValues.Contains(cav2_2).ShouldEqual(true);
            parsed_pvaValues.Contains(cav2_2).ShouldEqual(true);

            var parsedValues = _checkoutAttributeParser.ParseValues(attributes, ca3.Id);
            parsedValues.Count.ShouldEqual(1);
            parsedValues.Contains("Some custom text goes here").ShouldEqual(true);
            parsedValues.Contains("Some other custom text").ShouldEqual(false);
        }

        //[Test]
        //public void Can_add_render_attributes_withoutPrices()
        //{
        //    string attributes = "";
        //    //color: green
        //    attributes = _checkoutAttributeParser.AddCheckoutAttribute(attributes, ca1, cav1_1.Id.ToString());
        //    //custom option: option 1, option 2
        //    attributes = _checkoutAttributeParser.AddCheckoutAttribute(attributes, ca2, cav2_1.Id.ToString());
        //    attributes = _checkoutAttributeParser.AddCheckoutAttribute(attributes, ca2, cav2_2.Id.ToString());
        //    //custom text
        //    attributes = _checkoutAttributeParser.AddCheckoutAttribute(attributes, ca3, "Some custom text goes here");


        //    var customer = new Customer();
        //    string formattedAttributes = _checkoutAttributeFormatter.FormatAttributes(attributes, customer, "<br />", false, false);
        //    formattedAttributes.ShouldEqual("Color: Green<br />Custom option: Option 1<br />Custom option: Option 2<br />Custom text: Some custom text goes here");
        //}
    }
}
