using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Search;
using SmartStore.Services;
using SmartStore.Services.Localization;
using SmartStore.Services.Search;
using SmartStore.Services.Search.Modelling;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Modelling;
using SmartStore.Web.Framework.Validators;

namespace SmartStore.Web.Framework.Tests.Modelling
{
    [Validator(typeof(ProductListModelValidator))]
    public class ProductListModel : ModelBase
    {
        [SmartResourceDisplayName("Test.Ids")]
        [ModelBinder(typeof(CommaSeparatedModelBinder))]
        public int[] Ids { get; set; }

        [SmartResourceDisplayName("Test.Name")]
        public string Name { get; set; }

        [SmartResourceDisplayName("Test.Quantity")]
        public int Quantity { get; set; }
    }

    public class ProductListModelValidator : AbstractValidator<ProductListModel>
    {
        public ProductListModelValidator()
        {
            RuleFor(x => x.Name).NotEmpty();
        }
    }

    public class PriceModel : ModelBase
    {
        public decimal Price { get; set; }
        public decimal OldPrice { get; set; }
        public float Rate { get; set; }
        public System.Collections.Generic.List<PriceLocalModel> Locales { get; set; }
    }

    public class PriceLocalModel
    {
        public double Weight { get; set; }
    }

    public class BindingTestController : Controller
    {
        [HttpPost, SetWorkingCulture]
        public IActionResult Prices(PriceModel model)
        {
            return Json(new
            {
                price = model.Price,
                oldPrice = model.OldPrice,
                rate = model.Rate,
                weight = model.Locales?.FirstOrDefault()?.Weight,
                errors = string.Join("|", ModelState.Values.SelectManyErrors())
            });
        }

        [HttpPost]
        public IActionResult Products(ProductListModel model)
        {
            return Json(new
            {
                ids = model.Ids,
                name = model.Name,
                quantity = model.Quantity,
                note = model.CustomProperties.TryGetValue("Note", out var note) ? note : null,
                errors = string.Join("|", ModelState.Values.SelectManyErrors())
            });
        }

        public IActionResult Search(CatalogSearchQuery query)
        {
            return Json(new { term = query.Term, pageIndex = query.PageIndex });
        }
    }

    internal static class ModelStateTestExtensions
    {
        public static System.Collections.Generic.IEnumerable<string> SelectManyErrors(this System.Collections.Generic.IEnumerable<Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateEntry> entries)
        {
            foreach (var entry in entries)
                foreach (var error in entry.Errors)
                    yield return error.ErrorMessage;
        }
    }

    [TestFixture]
    public class ModelBindingTests
    {
        private IHost _host;
        private HttpClient _client;
        private Language _language;

        [OneTimeSetUp]
        public async Task StartHost()
        {
            // An installed shop: the validator messages come from string resources only then. No connection is opened.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";

            // The working language's resources, as LocalizationService would return them.
            var localization = new Mock<ILocalizationService>();
            localization
                .Setup(x => x.GetResource(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((string key, int languageId, bool log, string defaultValue, bool returnEmpty) => key switch
                {
                    "Test.Name" => "Produktname",
                    "Test.Quantity" => "Menge",
                    "Validation.NotEmptyValidator" => "'{PropertyName}' darf nicht leer sein.",
                    _ => returnEmpty ? defaultValue : key
                });

            _language = new Language { Id = 2, LanguageCulture = "de-DE" };

            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingLanguage).Returns(() => _language);
            workContext.SetupGet(x => x.CurrentCustomer).Returns(new SmartStore.Core.Domain.Customers.Customer());
            workContext.SetupGet(x => x.WorkingCurrency).Returns(new Currency { Id = 1, CurrencyCode = "EUR" });

            var storeContext = new Mock<IStoreContext>();
            storeContext.SetupGet(x => x.CurrentStore).Returns(new Store { Id = 1 });

            var commonServices = new Mock<ICommonServices>();
            commonServices.SetupGet(x => x.WorkContext).Returns(workContext.Object);
            commonServices.SetupGet(x => x.StoreContext).Returns(storeContext.Object);
            commonServices.SetupGet(x => x.Localization).Returns(localization.Object);
            commonServices.SetupGet(x => x.Permissions).Returns(Mock.Of<SmartStore.Core.Security.IPermissionService>());

            _host = await new HostBuilder()
                .ConfigureWebHost(web => web
                    .UseTestServer()
                    .ConfigureServices(services =>
                    {
                        services.AddHttpContextAccessor();
                        services.AddRouting();
                        services.AddScoped(_ => workContext.Object);
                        services.AddScoped(_ => localization.Object);
                        services.AddScoped<ICatalogSearchQueryFactory>(sp => new CatalogSearchQueryFactory(
                            sp.GetRequiredService<IHttpContextAccessor>(),
                            new CatalogSettings(),
                            new SearchSettings(),
                            commonServices.Object,
                            Mock.Of<ICatalogSearchQueryAliasMapper>()));
                        services.AddControllers()
                            .AddApplicationPart(typeof(BindingTestController).Assembly)
                            .AddSmartModelBinding(name => name == "PropertyValueInvalid" ? "Der Wert '{0}' für '{1}' ist ungültig." : null);
                    })
                    .Configure(app =>
                    {
                        app.UseRouting();
                        app.UseEndpoints(endpoints => endpoints.MapControllerRoute("default", "{controller}/{action}"));
                    }))
                .StartAsync();

            _client = _host.GetTestClient();
        }

        [OneTimeTearDown]
        public async Task StopHost()
        {
            _client.Dispose();
            await _host.StopAsync();
            _host.Dispose();
            DataSettings.Reload();
        }

        private async Task<JsonElement> PostAsync(string url, params (string, string)[] form)
        {
            var content = new FormUrlEncodedContent(System.Linq.Enumerable.Select(form, x => new System.Collections.Generic.KeyValuePair<string, string>(x.Item1, x.Item2)));
            var response = await _client.PostAsync(url, content);
            var body = await response.Content.ReadAsStringAsync();
            Assert.That(response.IsSuccessStatusCode, Is.True, body);
            return JsonDocument.Parse(body).RootElement;
        }

        [Test]
        public async Task Binds_comma_separated_list_and_localizes_validation_messages()
        {
            var result = await PostAsync("/BindingTest/Products",
                ("Ids", "3, 1,,20"), ("Name", ""), ("Quantity", "7"), ("CustomProperties[Note]", "gift"));

            Assert.That(result.GetProperty("ids").EnumerateArray().Select(x => x.GetInt32()), Is.EqualTo(new[] { 3, 1, 20 }));
            Assert.That(result.GetProperty("quantity").GetInt32(), Is.EqualTo(7));
            Assert.That(result.GetProperty("note").GetString(), Is.EqualTo("gift"));
            // The FluentValidation message from the "Validation." resource, with the SmartResourceDisplayName of the property.
            Assert.That(result.GetProperty("errors").GetString(), Is.EqualTo("'Produktname' darf nicht leer sein."));
        }

        [Test]
        public async Task Localizes_conversion_errors_with_the_display_name()
        {
            var result = await PostAsync("/BindingTest/Products", ("Ids", "1"), ("Name", "Shirt"), ("Quantity", "abc"));

            Assert.That(result.GetProperty("name").GetString(), Is.EqualTo("Shirt"));
            Assert.That(result.GetProperty("errors").GetString(), Is.EqualTo("Der Wert 'abc' für 'Menge' ist ungültig."));
        }

        // A NumericTextBox (<input type="number">) posts an invariant value and names its field in "__Invariant";
        // a text input posts the value as the user typed it in the working culture.
        [TestCase("de-DE", "1234.5", "1234,5")]
        [TestCase("de-DE", "1234.5000", "1.234,5")]
        [TestCase("en-US", "1234.5", "1,234.5")]
        [TestCase("en-US", "1234.5000", "1234.5")]
        public async Task Binds_number_inputs_invariantly_and_text_inputs_with_the_working_culture(string culture, string numberValue, string textValue)
        {
            _language.LanguageCulture = culture;

            var result = await PostAsync("/BindingTest/Prices",
                ("Price", numberValue), ("__Invariant", "Price"),
                ("Rate", "0.25"), ("__Invariant", "Rate"),
                ("Locales[0].Weight", "2.75"), ("__Invariant", "Locales[0].Weight"),
                ("OldPrice", textValue));

            Assert.That(result.GetProperty("errors").GetString(), Is.Empty);
            Assert.That(result.GetProperty("price").GetDecimal(), Is.EqualTo(1234.5m));
            Assert.That(result.GetProperty("rate").GetSingle(), Is.EqualTo(0.25f));
            Assert.That(result.GetProperty("weight").GetDouble(), Is.EqualTo(2.75d));
            Assert.That(result.GetProperty("oldPrice").GetDecimal(), Is.EqualTo(1234.5m));
        }

        [Test]
        public async Task Reads_1_234_by_the_kind_of_input_under_de_DE()
        {
            _language.LanguageCulture = "de-DE";

            var result = await PostAsync("/BindingTest/Prices",
                ("Price", "1.234"), ("__Invariant", "Price"),
                ("OldPrice", "1.234"));

            Assert.That(result.GetProperty("price").GetDecimal(), Is.EqualTo(1.234m));
            Assert.That(result.GetProperty("oldPrice").GetDecimal(), Is.EqualTo(1234m));
        }

        [Test]
        public async Task Binds_catalog_search_query_from_term_and_page()
        {
            var response = await _client.GetAsync("/BindingTest/Search?q=shirt&i=3");
            var body = await response.Content.ReadAsStringAsync();
            Assert.That(response.IsSuccessStatusCode, Is.True, body);

            var result = JsonDocument.Parse(body).RootElement;
            Assert.That(result.GetProperty("term").GetString(), Is.EqualTo("shirt"));
            // "i" is the 1-based page; the query's page index is 0-based.
            Assert.That(result.GetProperty("pageIndex").GetInt32(), Is.EqualTo(2));
        }
    }

    [TestFixture]
    public class CultureJsonTests
    {
        [TestCase("en-US", "1,234.57")]
        [TestCase("de-DE", "1.234,57")]
        public void Sends_two_number_decimals_to_the_client(string cultureName, string expected)
        {
            var culture = new CultureInfo(cultureName);
            var json = JsonDocument.Parse(SetWorkingCultureAttribute.CreateCultureJson(culture)).RootElement;

            var decimals = json.GetProperty("numberFormat").GetProperty("decimals").GetInt32();
            Assert.That(decimals, Is.EqualTo(2));
            // underscore.mixins.js formats with 'N' and these decimals.
            Assert.That(1234.57m.ToString("N" + decimals, culture), Is.EqualTo(expected));
        }
    }
}
