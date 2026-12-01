using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Razor.Hosting;
using NUnit.Framework;
using SmartStore.Admin.Infrastructure;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Admin.Tests.Infrastructure
{
    [TestFixture]
    public class AdminViewsTests
    {
        [Test]
        public void Views_compile_under_the_Administration_path()
        {
            var paths = typeof(AdminMenu).Assembly
                .GetCustomAttributes<RazorCompiledItemAttribute>()
                .Select(x => x.Identifier)
                .ToList();

            // The paths AdminThemedAttribute and _ViewStart use, not the project-relative /Views/...
            Assert.That(paths, Does.Contain("/Administration/Views/_ViewStart.cshtml"));
            Assert.That(paths, Does.Contain("/Administration/Views/Shared/Layouts/_AdminLayout.cshtml"));
            Assert.That(paths.Where(x => !x.StartsWith("/Administration/Views/")), Is.Empty);

            // ManageController.AccessDeniedPartialView loads this view by path.
            Assert.That(paths, Does.Contain("/Administration/Views/Security/AccessDenied.cshtml"));
        }

        [Test]
        public void Every_menu_item_provider_has_an_editor_template_named_exactly_after_it()
        {
            // Menu/_CreateOrUpdate.Item.General renders Html.Editor(..., "MenuItem." + ProviderName). Linux looks views up
            // case-sensitively, so the template file name must match the registered provider name exactly.
            var providerNames = new[] { typeof(MenuItemProviderAttribute).Assembly, typeof(AdminMenu).Assembly }
                .SelectMany(x => x.GetTypes())
                .Where(x => typeof(IMenuItemProvider).IsAssignableFrom(x) && !x.IsAbstract)
                .Select(x => x.GetCustomAttribute<MenuItemProviderAttribute>()?.ProviderName)
                .Where(x => x != null)
                .ToList();

            var paths = typeof(AdminMenu).Assembly
                .GetCustomAttributes<RazorCompiledItemAttribute>()
                .Select(x => x.Identifier)
                .ToList();

            Assert.That(providerNames, Is.SupersetOf(new[] { "entity", "catalog", "route" }));

            foreach (var name in providerNames)
            {
                Assert.That(paths, Does.Contain($"/Administration/Views/Menu/EditorTemplates/MenuItem.{name}.cshtml"), name);
            }
        }
    }
}
