using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Blogs;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Configuration;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.DataExchange;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Messages;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Domain.Tax;
using SmartStore.Services.Blogs;
using SmartStore.Services.Common;
using SmartStore.Services.Configuration;
using SmartStore.Services.Customers;
using SmartStore.Services.DataExchange;
using SmartStore.Services.Directory;
using SmartStore.Services.Localization;
using SmartStore.Services.Messages;
using SmartStore.Services.Stores;
using SmartStore.Services.Tax;

namespace SmartStore.WebApi.Tests
{
    /// <summary>
    /// The store, localization, directory and content OData controllers (#134) on the test host, over in-memory data.
    /// </summary>
    public partial class WebApiHostingTests
    {
        private List<Country> _countries;
        private List<Setting> _settings;
        private Mock<ISettingService> _settingService;
        private Mock<ILocalizedEntityService> _localizedEntityService;
        private Mock<INewsLetterSubscriptionService> _newsLetterSubscriptionService;

        private void AddStoreContentServices(IServiceCollection services)
        {
            var us = new Country { Id = 1, Name = "United States", TwoLetterIsoCode = "US", ThreeLetterIsoCode = "USA", DisplayOrder = 1 };
            us.StateProvinces.Add(new StateProvince { Id = 10, CountryId = 1, Country = us, Name = "California", Abbreviation = "CA" });
            us.StateProvinces.Add(new StateProvince { Id = 11, CountryId = 1, Country = us, Name = "New York", Abbreviation = "NY" });
            var de = new Country { Id = 2, Name = "Germany", TwoLetterIsoCode = "DE", ThreeLetterIsoCode = "DEU", DisplayOrder = 2 };
            de.StateProvinces.Add(new StateProvince { Id = 20, CountryId = 2, Country = de, Name = "Berlin", Abbreviation = "BE" });
            _countries = new List<Country> { us, de };

            _settings = new List<Setting>
            {
                new Setting { Id = 1, Name = "catalogsettings.pagesize", Value = "12", StoreId = 0 },
                new Setting { Id = 2, Name = "storeinformationsettings.storeclosed", Value = "False", StoreId = 1 }
            };

            var olderPost = new BlogPost { Id = 1, Title = "Older", CreatedOnUtc = new DateTime(2026, 1, 1) };
            var newerPost = new BlogPost { Id = 2, Title = "Newer", CreatedOnUtc = new DateTime(2026, 6, 1) };
            var comment = new BlogComment { Id = 40, BlogPostId = 2, BlogPost = newerPost, CommentText = "Nice", CreatedOnUtc = new DateTime(2026, 6, 2) };

            services.AddSingleton(Repository(_countries));
            services.AddSingleton(Repository(_countries.SelectMany(x => x.StateProvinces).ToList()));
            services.AddSingleton(Repository(_settings));
            services.AddSingleton(Repository(new List<Store> { new Store { Id = 1, Name = "My Store", Url = "http://www.mystore.com/", Hosts = "mystore.com", DisplayOrder = 1 } }));
            services.AddSingleton(Repository(new List<StoreMapping> { new StoreMapping { Id = 1, EntityName = "Product", EntityId = 1, StoreId = 1 } }));
            services.AddSingleton(Repository(new List<Language> { new Language { Id = 1, Name = "English", LanguageCulture = "en-US", UniqueSeoCode = "en" } }));
            services.AddSingleton(Repository(new List<LocalizedProperty> { new LocalizedProperty { Id = 1, EntityId = 1, LanguageId = 1, LocaleKeyGroup = "Product", LocaleKey = "Name", LocaleValue = "Schuh" } }));
            services.AddSingleton(Repository(new List<Currency> { new Currency { Id = 1, Name = "US Dollar", CurrencyCode = "USD", Rate = 1m } }));
            services.AddSingleton(Repository(new List<MeasureWeight> { new MeasureWeight { Id = 1, Name = "lb(s)", SystemKeyword = "lb", Ratio = 1m } }));
            services.AddSingleton(Repository(new List<MeasureDimension> { new MeasureDimension { Id = 1, Name = "inch(es)", SystemKeyword = "inch", Ratio = 1m } }));
            services.AddSingleton(Repository(new List<TaxCategory> { new TaxCategory { Id = 1, Name = "Books" } }));
            services.AddSingleton(Repository(new List<UrlRecord> { new UrlRecord { Id = 1, EntityName = "Product", EntityId = 1, Slug = "shoe", IsActive = true } }));
            services.AddSingleton(Repository(new List<GenericAttribute> { new GenericAttribute { Id = 99, EntityId = 1, KeyGroup = "Product", Key = "Color", Value = "Red" } }));
            services.AddSingleton(Repository(new List<SyncMapping> { new SyncMapping { Id = 1, EntityId = 1, SourceKey = "A1", EntityName = "Product", ContextName = "ERP" } }));
            services.AddSingleton(Repository(new List<BlogPost> { olderPost, newerPost }));
            services.AddSingleton(Repository(new List<BlogComment> { comment }));
            services.AddSingleton(Repository(new List<CustomerContent> { comment, new CustomerContent { Id = 41, CreatedOnUtc = new DateTime(2026, 6, 3) } }));
            services.AddSingleton(Repository(new List<NewsLetterSubscription> { new NewsLetterSubscription { Id = 1, Email = "a@example.com", Active = true, StoreId = 1 } }));

            _settingService = new Mock<ISettingService>();
            _localizedEntityService = new Mock<ILocalizedEntityService>();
            _localizedEntityService
                .Setup(x => x.InsertLocalizedProperty(It.IsAny<LocalizedProperty>()))
                .Callback((LocalizedProperty x) => x.Id = 2);
            _newsLetterSubscriptionService = new Mock<INewsLetterSubscriptionService>();

            services.AddSingleton(_settingService.Object);
            services.AddSingleton(_localizedEntityService.Object);
            services.AddSingleton(_newsLetterSubscriptionService.Object);
            services.AddSingleton(new Mock<IBlogService>().Object);
            services.AddSingleton(new Mock<ICustomerContentService>().Object);
            services.AddSingleton(new Mock<ICountryService>().Object);
            services.AddSingleton(new Mock<IStateProvinceService>().Object);
            services.AddSingleton(new Mock<IStoreService>().Object);
            services.AddSingleton(new Mock<IStoreMappingService>().Object);
            services.AddSingleton(new Mock<ILanguageService>().Object);
            services.AddSingleton(new Mock<ICurrencyService>().Object);
            services.AddSingleton(new Mock<IMeasureService>().Object);
            services.AddSingleton(new Mock<ITaxCategoryService>().Object);
            services.AddSingleton(new Mock<IGenericAttributeService>().Object);
            services.AddSingleton(new Mock<ISyncMappingService>().Object);
        }

        private static IRepository<T> Repository<T>(List<T> entities) where T : BaseEntity
        {
            var repository = new Mock<IRepository<T>>();
            repository.SetupGet(x => x.Table).Returns(() => entities.AsQueryable());
            repository.SetupGet(x => x.TableUntracked).Returns(() => entities.AsQueryable());
            repository.Setup(x => x.GetByIdAsync(It.IsAny<object>())).ReturnsAsync((object id) => entities.FirstOrDefault(x => x.Id == (int)id));

            return repository.Object;
        }

        [TestCase("Settings")]
        [TestCase("Stores")]
        [TestCase("StoreMappings")]
        [TestCase("Languages")]
        [TestCase("LocalizedProperties")]
        [TestCase("Countries")]
        [TestCase("StateProvinces")]
        [TestCase("Currencies")]
        [TestCase("MeasureWeights")]
        [TestCase("MeasureDimensions")]
        [TestCase("TaxCategories")]
        [TestCase("UrlRecords")]
        [TestCase("GenericAttributes")]
        [TestCase("SyncMappings")]
        [TestCase("BlogPosts")]
        [TestCase("BlogComments")]
        [TestCase("NewsLetterSubscriptions")]
        public async Task Entity_set_and_entity_are_routed(string entitySet)
        {
            var (status, body) = await SendSigned(HttpMethod.Get, $"/odata/v1/{entitySet}");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);

            var first = ((JArray)JObject.Parse(body)["value"]).First();
            var id = (int)first["Id"];

            (status, body) = await SendSigned(HttpMethod.Get, $"/odata/v1/{entitySet}({id})");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((int)JObject.Parse(body)["Id"], Is.EqualTo(id));

            (status, body) = await SendSigned(HttpMethod.Get, $"/odata/v1/{entitySet}({id})/Id");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
        }

        [Test]
        public async Task Countries_filter_by_iso_code_and_StateProvinces_navigation()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Countries?$filter=TwoLetterIsoCode%20eq%20'US'");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (string)x["ThreeLetterIsoCode"]), Is.EqualTo(new[] { "USA" }));

            // Country is a [DataContract] whose StateProvinces has no [DataMember], so the model leaves it out, as Web API OData 5.10 did:
            // $expand=StateProvinces is refused, and ~/Countries(1)/StateProvinces has no route (CountriesController.GetStateProvinces is unreachable).
            (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Countries?$filter=TwoLetterIsoCode%20eq%20'US'&$expand=StateProvinces");
            Assert.That(status, Is.EqualTo(HttpStatusCode.BadRequest), body);
            Assert.That(body, Does.Contain("Could not find a property named 'StateProvinces'"));

            (status, _) = await SendSigned(HttpMethod.Get, "/odata/v1/Countries(1)/StateProvinces");
            Assert.That(status, Is.EqualTo(HttpStatusCode.NotFound));

            // The states of a country, as clients get them.
            (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/StateProvinces?$filter=CountryId%20eq%201");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (string)x["Abbreviation"]), Is.EqualTo(new[] { "CA", "NY" }));

            (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/StateProvinces(20)/Country");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((string)JObject.Parse(body)["TwoLetterIsoCode"], Is.EqualTo("DE"));
        }

        [Test]
        public async Task Post_LocalizedProperty_inserts_the_body()
        {
            var json = "{\"EntityId\":3,\"LanguageId\":1,\"LocaleKeyGroup\":\"Product\",\"LocaleKey\":\"Name\",\"LocaleValue\":\"Stiefel\"}";
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/LocalizedProperties", json: json);

            Assert.That(status, Is.EqualTo(HttpStatusCode.Created), body);
            Assert.That((int)JObject.Parse(body)["Id"], Is.EqualTo(2));
            Assert.That((string)JObject.Parse(body)["LocaleValue"], Is.EqualTo("Stiefel"));
            _localizedEntityService.Verify(x => x.InsertLocalizedProperty(It.Is<LocalizedProperty>(p =>
                p.EntityId == 3 && p.LanguageId == 1 && p.LocaleKeyGroup == "Product" && p.LocaleKey == "Name" && p.LocaleValue == "Stiefel")), Times.Once);
        }

        [Test]
        public async Task Patch_Setting_updates_only_the_value()
        {
            var setting = _settings.Single(x => x.Id == 2);
            var (status, body) = await SendSigned(new HttpMethod("PATCH"), "/odata/v1/Settings(2)", json: "{\"Value\":\"True\"}");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((string)JObject.Parse(body)["Value"], Is.EqualTo("True"));
            Assert.That(setting.Name, Is.EqualTo("storeinformationsettings.storeclosed"));
            Assert.That(setting.StoreId, Is.EqualTo(1));
            _settingService.Verify(x => x.UpdateSetting(It.Is<Setting>(s => s.Id == 2 && s.Value == "True"), true), Times.Once);
        }

        [Test]
        public async Task BlogComments_are_the_blog_comments_of_the_customer_content()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/BlogComments");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (int)x["Id"]), Is.EqualTo(new[] { 40 }));

            (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/BlogComments(40)/BlogPost");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((string)JObject.Parse(body)["Title"], Is.EqualTo("Newer"));
        }

        [Test]
        public async Task NewsLetterSubscription_post_reads_publishevent()
        {
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/NewsLetterSubscriptions?publishevent=false", json: "{\"Email\":\"b@example.com\",\"Active\":true,\"StoreId\":1}");

            Assert.That(status, Is.EqualTo(HttpStatusCode.Created), body);
            _newsLetterSubscriptionService.Verify(x => x.InsertNewsLetterSubscription(It.Is<NewsLetterSubscription>(s => s.Email == "b@example.com"), false), Times.Once);
        }

        [Test]
        public async Task UrlRecords_cannot_be_changed()
        {
            var json = "{\"Id\":1,\"EntityName\":\"Product\",\"EntityId\":1,\"Slug\":\"x\"}";

            Assert.That((await SendSigned(HttpMethod.Post, "/odata/v1/UrlRecords", json: json)).Item1, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await SendSigned(HttpMethod.Put, "/odata/v1/UrlRecords(1)", json: json)).Item1, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await SendSigned(new HttpMethod("PATCH"), "/odata/v1/UrlRecords(1)", json: "{\"Slug\":\"x\"}")).Item1, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await SendSigned(HttpMethod.Delete, "/odata/v1/UrlRecords(1)")).Item1, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }
}
