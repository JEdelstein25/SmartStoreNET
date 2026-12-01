using System.Collections.Generic;
using System.Dynamic;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Caching;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.Themes;
using SmartStore.Services.Themes;
using SmartStore.Web.Framework.Theming;

namespace SmartStore.Web.Framework.Tests.Theming
{
    [TestFixture]
    public class ThemeVarsRepositoryTests
    {
        private static ExpandoObject Vars(string primary)
        {
            var vars = new ExpandoObject();
            ((IDictionary<string, object>)vars)["primary"] = primary;
            return vars;
        }

        private static object Primary(ExpandoObject vars) => ((IDictionary<string, object>)vars)["primary"];

        [Test]
        public void Saving_a_theme_variable_evicts_the_cached_variables_of_its_theme_and_store()
        {
            var cache = new MemoryCacheManager(new Work<ICacheScopeAccessor>(_ => new CacheScopeAccessor()));
            var service = new Mock<IThemeVariablesService>();
            service.Setup(x => x.GetThemeVariables("Flex", 1)).Returns(Vars("red"));
            service.Setup(x => x.GetThemeVariables("Flex", 2)).Returns(Vars("green"));

            var repo = new ThemeVarsRepository(service.Object, cache, null);
            Assert.That(Primary(repo.GetRawVariables("Flex", 1)), Is.EqualTo("red"));
            Assert.That(Primary(repo.GetRawVariables("Flex", 2)), Is.EqualTo("green"));

            service.Setup(x => x.GetThemeVariables("Flex", 1)).Returns(Vars("blue"));
            service.Setup(x => x.GetThemeVariables("Flex", 2)).Returns(Vars("yellow"));
            Assert.That(Primary(repo.GetRawVariables("Flex", 1)), Is.EqualTo("red"), "cached until a variable changes");

            var entry = new Mock<IHookedEntity>();
            entry.SetupGet(x => x.Entity).Returns(new ThemeVariable { Theme = "Flex", StoreId = 1, Name = "primary", Value = "blue" });
            var consumer = new FrameworkCacheConsumer(cache);
            consumer.OnAfterSave(entry.Object);
            consumer.OnAfterSaveCompleted();

            Assert.That(Primary(repo.GetRawVariables("Flex", 1)), Is.EqualTo("blue"), "store 1 evicted");
            Assert.That(Primary(repo.GetRawVariables("Flex", 2)), Is.EqualTo("green"), "store 2 still cached");
        }
    }
}
