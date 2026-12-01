using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Moq;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Events;
using SmartStore.Services.Configuration;
using SmartStore.Services.Localization;
using SmartStore.Services.Stores;
using SmartStore.Tests;

namespace SmartStore.Services.Tests.Localization
{
    [TestFixture]
    public class LanguageServiceTests : ServiceTest
    {
        IRepository<Language> _languageRepo;
        IStoreMappingService _storeMappingService;
        IStoreService _storeService;
        IStoreContext _storeContext;
        ILanguageService _languageService;
        ISettingService _settingService;
        IEventPublisher _eventPublisher;
        LocalizationSettings _localizationSettings;

        [SetUp]
        public new void SetUp()
        {
            _languageRepo = new Mock<IRepository<Language>>().Object;
            var lang1 = new Language
            {
                Name = "English",
                LanguageCulture = "en-Us",
                FlagImageFileName = "us.png",
                Published = true,
                DisplayOrder = 1
            };
            var lang2 = new Language
            {
                Name = "Russian",
                LanguageCulture = "ru-Ru",
                FlagImageFileName = "ru.png",
                Published = true,
                DisplayOrder = 2
            };

            Mock.Get(_languageRepo).Setup(x => x.Table).Returns(new List<Language>() { lang1, lang2 }.AsQueryable());

            _storeMappingService = new Mock<IStoreMappingService>().Object;
            _storeService = new Mock<IStoreService>().Object;
            _storeContext = new Mock<IStoreContext>().Object;

            var cacheManager = new NullCache();

            _settingService = new Mock<ISettingService>().Object;

            _eventPublisher = new Mock<IEventPublisher>().Object;
            Mock.Get(_eventPublisher).Setup(x => x.Publish(It.IsAny<object>()));

            _localizationSettings = new LocalizationSettings();
            _languageService = new LanguageService(
                NullRequestCache.Instance,
                NullCache.Instance,
                _languageRepo,
                _settingService,
                _localizationSettings,
                _eventPublisher,
                _storeMappingService,
                _storeService,
                _storeContext);
        }

        [Test]
        public void Can_get_all_languages()
        {
            var languages = _languageService.GetAllLanguages();
            languages.ShouldNotBeNull();
            (languages.Count > 0).ShouldBeTrue();
        }
    }
}
