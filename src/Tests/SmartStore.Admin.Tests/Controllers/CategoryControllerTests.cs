using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Autofac;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Admin.Infrastructure;
using SmartStore.Admin.Models.Catalog;
using SmartStore.Core;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Discounts;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Events;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Logging;
using SmartStore.Rules;
using SmartStore.Services;
using SmartStore.Services.Catalog;
using SmartStore.Services.Common;
using SmartStore.Services.Discounts;
using SmartStore.Services.Helpers;
using SmartStore.Services.Localization;
using SmartStore.Services.Security;
using SmartStore.Services.Seo;
using SmartStore.Services.Stores;
using SmartStore.Services.Tasks;
using SmartStore.Web.Framework.Modelling;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Admin.Tests.Controllers
{
    // Binds and validates CategoryModel the way MVC does for the real action, then calls Create with that ModelState.
    public class CategoryCreateBindingController : Controller
    {
        public static ActionResult LastResult;

        [HttpPost]
        public ActionResult Create([FromServices] CategoryController categories, CategoryModel model, bool continueEditing, IFormCollection form)
        {
            categories.ControllerContext = ControllerContext;
            LastResult = categories.Create(model, continueEditing, form);
            return Ok();
        }
    }

    [TestFixture]
    public class CategoryControllerTests
    {
        private IEngine _previousEngine;
        private Mock<ICategoryService> _categoryService;
        private CategoryController _controller;

        [SetUp]
        public void SetUp()
        {
            // ToEntity and ValidateSeName resolve their services from the engine.
            _previousEngine = Singleton<IEngine>.Instance;
            var engine = new Mock<IEngine>();
            engine.Setup(x => x.Resolve<ITypeFinder>(It.IsAny<string>())).Returns(NullTypeFinder.Instance);
            engine.Setup(x => x.Resolve<IUrlRecordService>(It.IsAny<string>())).Returns(Mock.Of<IUrlRecordService>());
            engine.Setup(x => x.Resolve<SeoSettings>(It.IsAny<string>())).Returns(new SeoSettings());
            // Validation messages read the display names in the working language.
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingLanguage).Returns(new Language { Id = 1 });
            engine.Setup(x => x.Resolve<IWorkContext>(It.IsAny<string>())).Returns(workContext.Object);
            engine.Setup(x => x.Resolve<ILocalizationService>(It.IsAny<string>())).Returns(Mock.Of<ILocalizationService>());
            EngineContext.Replace(engine.Object);

            _categoryService = new Mock<ICategoryService>();

            var discountService = new Mock<IDiscountService>();
            discountService
                .Setup(x => x.GetAllDiscounts(It.IsAny<DiscountType?>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns(Enumerable.Empty<Discount>());

            // SaveStoreMappings and SaveAclMappings resolve their services through ICommonServices.
            var builder = new ContainerBuilder();
            builder.RegisterInstance(Mock.Of<IStoreMappingService>());
            builder.RegisterInstance(Mock.Of<IAclService>());

            var services = new Mock<ICommonServices>();
            services.SetupGet(x => x.Container).Returns(builder.Build());
            services.SetupGet(x => x.Notifier).Returns(Mock.Of<INotifier>());

            var templateService = new Mock<ICategoryTemplateService>();
            templateService
                .Setup(x => x.GetAllCategoryTemplates())
                .Returns(new List<CategoryTemplate> { new CategoryTemplate { Id = 1, Name = "Grid or lines" } });

            _controller = new CategoryController(
                _categoryService.Object,
                templateService.Object,
                Mock.Of<IProductService>(),
                Mock.Of<IUrlRecordService>(),
                Mock.Of<ILanguageService>(),
                Mock.Of<ILocalizationService>(),
                Mock.Of<ILocalizedEntityService>(),
                discountService.Object,
                Mock.Of<IAclService>(),
                Mock.Of<IStoreService>(),
                Mock.Of<IStoreMappingService>(),
                Mock.Of<IWorkContext>(),
                Mock.Of<ICustomerActivityService>(),
                Mock.Of<IRuleStorage>(),
                Mock.Of<IDateTimeHelper>(),
                new AdminAreaSettings(),
                new CatalogSettings(),
                Mock.Of<IEventPublisher>(),
                new Lazy<IGenericAttributeService>(() => Mock.Of<IGenericAttributeService>()),
                new Lazy<ITaskScheduler>(() => Mock.Of<ITaskScheduler>()),
                new Lazy<IScheduleTaskService>(() => Mock.Of<IScheduleTaskService>()));
            _controller.Services = services.Object;

            CategoryCreateBindingController.LastResult = null;
        }

        [TearDown]
        public void TearDown()
        {
            EngineContext.Replace(_previousEngine);
        }

        private async Task<ActionResult> PostCreate(params (string Key, string Value)[] form)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddSingleton(_controller);
            builder.Services.AddControllersWithViews()
                .AddApplicationPart(typeof(CategoryCreateBindingController).Assembly)
                .AddSmartModelBinding();

            await using var app = builder.Build();
            app.UseRouting();
            app.MapControllerRoute("default", "{controller}/{action}");
            await app.StartAsync();

            using var client = app.GetTestClient();
            var response = await client.PostAsync("/CategoryCreateBinding/Create",
                new FormUrlEncodedContent(form.Select(x => new KeyValuePair<string, string>(x.Key, x.Value))));

            Assert.That(response.IsSuccessStatusCode, Is.True, await response.Content.ReadAsStringAsync());
            return CategoryCreateBindingController.LastResult;
        }

        [Test]
        public async Task Create_rejects_a_category_without_a_name_and_saves_nothing()
        {
            var result = await PostCreate(("Name", ""), ("Alias", "no-name"), ("Published", "true"));

            Assert.That(result, Is.TypeOf<ViewResult>());
            var view = (ViewResult)result;
            Assert.That(view.ViewData.ModelState.IsValid, Is.False);
            Assert.That(view.ViewData.ModelState["Name"].Errors, Is.Not.Empty);
            // The form is shown again with what was posted and its lists rebuilt.
            var model = (CategoryModel)view.Model;
            Assert.That(model.Alias, Is.EqualTo("no-name"));
            Assert.That(model.AvailableCategoryTemplates.Select(x => x.Text), Is.EqualTo(new[] { "Grid or lines" }));
            _categoryService.Verify(x => x.InsertCategory(It.IsAny<Category>()), Times.Never);
        }

        [Test]
        public async Task Create_saves_a_valid_category_and_redirects_to_the_list()
        {
            Category inserted = null;
            _categoryService
                .Setup(x => x.InsertCategory(It.IsAny<Category>()))
                .Callback<Category>(x => { x.Id = 7; inserted = x; });

            var result = await PostCreate(("Name", "Garden tools"), ("Alias", "garden"), ("Published", "true"), ("DisplayOrder", "3"));

            Assert.That(inserted, Is.Not.Null);
            Assert.That(inserted.Name, Is.EqualTo("Garden tools"));
            Assert.That(inserted.Alias, Is.EqualTo("garden"));
            Assert.That(inserted.Published, Is.True);
            Assert.That(inserted.DisplayOrder, Is.EqualTo(3));
            _categoryService.Verify(x => x.InsertCategory(It.IsAny<Category>()), Times.Once);

            Assert.That(result, Is.TypeOf<RedirectToActionResult>());
            Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Index"));
        }

        [Test]
        public async Task Create_with_continue_editing_redirects_to_the_new_category_from_the_create_url()
        {
            _categoryService
                .Setup(x => x.InsertCategory(It.IsAny<Category>()))
                .Callback<Category>(x => x.Id = 7);

            var result = await PostCreate(("Name", "Garden tools"), ("Published", "true"), ("continueEditing", "true"));

            // The Create URL has no id to fall back on, so the redirect must carry the new one itself.
            Assert.That(result, Is.TypeOf<RedirectToActionResult>());
            Assert.That(await RedirectLocation("/admin/category/create", (RedirectToActionResult)result), Is.EqualTo("/admin/category/edit/7"));
        }

        /// <summary>
        /// Runs an action result on a request the admin route matched, as MVC does after the action returns, and returns the redirect's Location.
        /// </summary>
        private static async Task<string> RedirectLocation(string url, RedirectToActionResult result)
        {
            // Drop the URL helper of the request that ran the action, so the redirect is built from the admin request's route values.
            result.UrlHelper = null;

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddSmartRouting();
            builder.Services
                .AddControllers(o => o.Conventions.Add(new AdminAreaConvention()))
                .AddApplicationPart(typeof(CategoryController).Assembly);

            await using var app = builder.Build();
            app.UseRouting();
            app.Use(next => async context =>
            {
                var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
                Assert.That(action?.ControllerTypeInfo.AsType(), Is.EqualTo(typeof(CategoryController)), url);
                await result.ExecuteResultAsync(new ActionContext(context, context.GetRouteData(), action));
            });
            new RouteProvider().RegisterRoutes(app);
            await app.StartAsync();

            using var client = app.GetTestClient();
            var response = await client.PostAsync(url, null);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            return response.Headers.Location?.OriginalString;
        }
    }
}
