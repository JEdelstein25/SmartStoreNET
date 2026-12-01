using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Core.Plugins;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Services.Cms;
using SmartStore.Web.Framework.Filters;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.Filters
{
    public class FilterTestSmartController : SmartController
    {
        public IActionResult Throw() => throw new InvalidOperationException("boom");

        public IActionResult HasServices() => Content(Services == null ? "no" : "yes");

        public IActionResult CustomHead() => new CustomHeadViewResult();
    }

    /// <summary>
    /// A view result (SetWorkingCultureAttribute adds its script only to those) that writes the page's custom head parts
    /// instead of rendering a view.
    /// </summary>
    public class CustomHeadViewResult : ViewResult
    {
        public override Task ExecuteResultAsync(ActionContext context)
        {
            var head = context.HttpContext.RequestServices.GetRequiredService<IPageAssetsBuilder>().GenerateCustomHead();
            return context.HttpContext.Response.WriteAsync(head);
        }
    }

    public class FilterTestPublicController : PublicControllerBase
    {
        public IActionResult Index() => Content("");
    }

    public class FilterTestPlainController : Controller
    {
        public IActionResult Index() => Content("");
    }

    public class FilterTestCheckoutController : SmartController
    {
        public IActionResult PaymentMethod() => Content("");

        public IActionResult Completed() => Content("");
    }

    /// <summary>Marks the response of each action it runs on.</summary>
    public class FilterTestActionFilter : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context)
            => context.HttpContext.Response.Headers["X-Filter"] = "action";

        public void OnActionExecuted(ActionExecutedContext context) { }
    }

    /// <summary>Registers filters as a plugin does: its registrar runs after the framework's.</summary>
    public class FilterTestPluginRegistrar : IDependencyRegistrar
    {
        public void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            builder.RegisterType<FilterTestActionFilter>()
                .AsActionFilterFor<FilterTestCheckoutController>(x => x.PaymentMethod())
                .InstancePerLifetimeScope();
        }

        public int Order => 100;
    }

    [TestFixture]
    public class MvcFilterRegistrationTests
    {
        private WebApplication _app;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            // An installed shop: the framework adds its controller filters only then.
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string> { ["sm:EnableDynamicDiscovery"] = "false" });
            builder.Services.AddControllers().AddApplicationPart(typeof(MvcFilterRegistrationTests).Assembly);
            builder.Services.AddScoped(_ => new Mock<IProviderManager>().Object);
            builder.Host.UseSmartStoreEngine();

            _app = builder.Build();

            // SetWorkingCultureAttribute reads the working language, which needs the database; a fixed work context stands in.
            // "?culture=" picks the working language per request (default en-US).
            var storeContext = new Mock<IStoreContext>();
            storeContext.SetupGet(x => x.CurrentStore).Returns(new Store { Id = 1 });
            _app.Use((context, next) =>
            {
                var culture = context.Request.Query["culture"].ToString();
                var language = new Language { Id = 1, LanguageCulture = culture.HasValue() ? culture : "en-US", UniqueSeoCode = culture.HasValue() ? culture.Substring(0, 2) : "en" };
                var workContext = new Mock<IWorkContext>();
                workContext.SetupGet(x => x.WorkingLanguage).Returns(language);
                workContext.SetupGet(x => x.CurrentCustomer).Returns(new Customer());

                // The page assets builder reads SEO settings and the store, which come from the database.
                var scope = context.RequestServices.GetRequiredService<ILifetimeScope>().BeginLifetimeScope(b =>
                {
                    b.RegisterInstance(workContext.Object);
                    b.RegisterInstance(storeContext.Object);
                    b.RegisterInstance(new SeoSettings());
                    // The menu filters read the menus of full views from the database; there are none.
                    b.RegisterInstance(new Mock<IMenuStorage>().Object);
                    b.RegisterInstance(new DbQuerySettings(true, true));
                });
                context.Response.RegisterForDispose(scope);
                context.RequestServices = new AutofacServiceProvider(scope);
                return next(context);
            });
            _app.MapControllerRoute("default", "{controller}/{action}");
            await _app.StartAsync();
        }

        [OneTimeTearDown]
        public async Task TearDown()
        {
            await _app.DisposeAsync();
            DataSettings.Reload();
        }

        private IList<Type> FilterTypes<TController>()
        {
            var actions = _app.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items;
            var action = actions.OfType<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()
                .First(x => x.ControllerTypeInfo == typeof(TController));

            return action.FilterDescriptors.Select(x => x.Filter is ServiceFilterAttribute sf ? sf.ServiceType : x.Filter.GetType()).ToList();
        }

        [Test]
        public void Adds_framework_filters_by_controller_type()
        {
            Assert.That(FilterTypes<FilterTestSmartController>(), Does.Contain(typeof(HandleExceptionFilter)).And.Contain(typeof(SetWorkingCultureAttribute)).And.Not.Contain(typeof(CookieConsentFilter)));
            Assert.That(FilterTypes<FilterTestPublicController>(), Does.Contain(typeof(HandleExceptionFilter)).And.Contain(typeof(CookieConsentFilter)));
            Assert.That(FilterTypes<FilterTestPlainController>(), Does.Not.Contain(typeof(HandleExceptionFilter)).And.Not.Contain(typeof(CookieConsentFilter)));
        }

        [Test]
        public async Task Exception_of_an_ajax_action_becomes_json_error()
        {
            var client = _app.GetTestClient();
            var request = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, "/FilterTestSmart/Throw");
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");

            var response = await client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError), body);
            Assert.That(body, Does.Contain("\"error\":true").And.Contain("boom"));
        }

        [Test]
        public async Task Filter_registered_for_an_action_runs_only_on_that_action()
        {
            var client = _app.GetTestClient();

            var registered = await client.GetAsync("/FilterTestCheckout/PaymentMethod");
            var other = await client.GetAsync("/FilterTestCheckout/Completed");

            Assert.That(registered.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(registered.Headers.TryGetValues("X-Filter", out var values) ? values : null, Is.EqualTo(new[] { "action" }));
            Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(other.Headers.Contains("X-Filter"), Is.False);
        }

        [Test]
        public async Task Non_en_US_request_gets_the_culture_script_in_the_page_head()
        {
            var response = await _app.GetTestClient().GetAsync("/FilterTestSmart/CustomHead?culture=de-DE");
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(body, Does.Contain("SmartStore.globalization.culture = ").And.Contain("\"name\":\"de-DE\""));
        }

        [Test]
        public async Task Controllers_come_from_the_container()
        {
            var body = await _app.GetTestClient().GetStringAsync("/FilterTestSmart/HasServices");
            Assert.That(body, Is.EqualTo("yes"));
        }
    }
}
