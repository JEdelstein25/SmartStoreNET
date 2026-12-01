using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net.Http;
using System.Threading.Tasks;
using Autofac;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Admin.Models.Topics;
using SmartStore.Core;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Topics;
using SmartStore.Core.Events;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Localization;
using SmartStore.Core.Logging;
using SmartStore.Services;
using SmartStore.Services.Cms;
using SmartStore.Services.Localization;
using SmartStore.Services.Security;
using SmartStore.Services.Seo;
using SmartStore.Services.Stores;
using SmartStore.Services.Topics;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Admin.Tests.Controllers
{
    // Binds and validates TopicModel the way MVC does for the real action, then calls Edit with that ModelState.
    public class TopicEditBindingController : Controller
    {
        public static ActionResult LastResult;

        [HttpPost]
        public ActionResult Edit([FromServices] TopicController topics, TopicModel model, IFormCollection form)
        {
            topics.ControllerContext = ControllerContext;
            LastResult = topics.Edit(model, false, form);
            return Ok();
        }
    }

    [TestFixture]
    public class TopicControllerTests
    {
        private IEngine _previousEngine;

        [SetUp]
        public void SetUp()
        {
            // ToEntity and ValidateSeName resolve their services from the engine.
            _previousEngine = Singleton<IEngine>.Instance;
            var engine = new Mock<IEngine>();
            engine.Setup(x => x.Resolve<ITypeFinder>(It.IsAny<string>())).Returns(NullTypeFinder.Instance);
            engine.Setup(x => x.Resolve<IUrlRecordService>(It.IsAny<string>())).Returns(Mock.Of<IUrlRecordService>());
            engine.Setup(x => x.Resolve<SeoSettings>(It.IsAny<string>())).Returns(new SeoSettings());
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingLanguage).Returns(new Language { Id = 1 });
            engine.Setup(x => x.Resolve<IWorkContext>(It.IsAny<string>())).Returns(workContext.Object);
            engine.Setup(x => x.Resolve<ILocalizationService>(It.IsAny<string>())).Returns(Mock.Of<ILocalizationService>());
            EngineContext.Replace(engine.Object);

            TopicEditBindingController.LastResult = null;
        }

        [TearDown]
        public void TearDown()
        {
            EngineContext.Replace(_previousEngine);
        }

        [Test]
        public async Task Edit_saves_the_localized_titles_of_each_language()
        {
            var topic = new Topic { Id = 4, SystemName = "AboutUs", Title = "About us" };
            var topicService = new Mock<ITopicService>();
            topicService.Setup(x => x.GetTopicById(4)).Returns(topic);

            // (property, language, value) of every string localized value Edit saves.
            var saved = new List<(string Property, int LanguageId, string Value)>();
            var localizedEntityService = new Mock<ILocalizedEntityService>();
            localizedEntityService
                .Setup(x => x.SaveLocalizedValue(It.IsAny<Topic>(), It.IsAny<Expression<Func<Topic, string>>>(), It.IsAny<string>(), It.IsAny<int>()))
                .Callback<Topic, Expression<Func<Topic, string>>, string, int>((_, key, value, languageId) =>
                    saved.Add((((MemberExpression)key.Body).Member.Name, languageId, value)));

            // SaveStoreMappings and SaveAclMappings resolve their services through ICommonServices.
            var builder = new ContainerBuilder();
            builder.RegisterInstance(Mock.Of<IStoreMappingService>());
            builder.RegisterInstance(Mock.Of<IAclService>());
            var services = new Mock<ICommonServices>();
            services.SetupGet(x => x.Container).Returns(builder.Build());
            services.SetupGet(x => x.Notifier).Returns(Mock.Of<INotifier>());
            services.SetupGet(x => x.EventPublisher).Returns(Mock.Of<IEventPublisher>());

            var controller = new TopicController(
                topicService.Object,
                Mock.Of<ILanguageService>(),
                localizedEntityService.Object,
                Mock.Of<IStoreMappingService>(),
                Mock.Of<IUrlRecordService>(),
                Mock.Of<IAclService>(),
                Mock.Of<IMenuStorage>(),
                Mock.Of<ILinkResolver>());
            controller.Services = services.Object;

            var result = await PostEdit(controller,
                ("Id", "4"),
                ("SystemName", "AboutUs"),
                ("Title", "About us"),
                ("Locales[0].LanguageId", "2"),
                ("Locales[0].Title", "Über uns"),
                ("Locales[1].LanguageId", "3"),
                ("Locales[1].Title", "À propos"));

            Assert.That(result, Is.TypeOf<RedirectToActionResult>());
            Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("List"));
            topicService.Verify(x => x.UpdateTopic(topic), Times.Once);

            var titles = saved.Where(x => x.Property == nameof(Topic.Title)).Select(x => (x.LanguageId, x.Value)).ToList();
            Assert.That(titles, Is.EquivalentTo(new[] { (2, "Über uns"), (3, "À propos") }));
        }

        private static async Task<ActionResult> PostEdit(TopicController controller, params (string Key, string Value)[] form)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddSingleton(controller);
            // TopicValidator takes a Localizer for its messages.
            builder.Services.AddSingleton<Localizer>((key, args) => new LocalizedString(key));
            builder.Services.AddControllersWithViews()
                .AddApplicationPart(typeof(TopicEditBindingController).Assembly)
                .AddSmartModelBinding();

            await using var app = builder.Build();
            app.UseRouting();
            app.MapControllerRoute("default", "{controller}/{action}");
            await app.StartAsync();

            using var client = app.GetTestClient();
            var response = await client.PostAsync("/TopicEditBinding/Edit",
                new FormUrlEncodedContent(form.Select(x => new KeyValuePair<string, string>(x.Key, x.Value))));

            Assert.That(response.IsSuccessStatusCode, Is.True, await response.Content.ReadAsStringAsync());
            return TopicEditBindingController.LastResult;
        }
    }
}
