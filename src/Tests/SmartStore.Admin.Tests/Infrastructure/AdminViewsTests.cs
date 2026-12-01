using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Razor.Hosting;
using NUnit.Framework;
using SmartStore.Admin.Infrastructure;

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
    }
}
