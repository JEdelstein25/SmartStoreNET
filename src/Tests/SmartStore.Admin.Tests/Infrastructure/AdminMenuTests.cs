using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using SmartStore.Admin.Infrastructure;
using SmartStore.Utilities;

namespace SmartStore.Admin.Tests.Infrastructure
{
    [TestFixture]
    public class AdminMenuTests
    {
        [Test]
        public void Sitemap_config_converts_to_the_admin_menu()
        {
            var doc = XDocument.Load(CommonHelper.MapPath(AdminMenu.SitemapPath));
            var root = AdminMenu.ConvertSitemapNodeToMenuItemNode(doc.Root.Elements("siteMapNode").First());

            Assert.That(root.Value.Id, Is.EqualTo("home"));

            var products = root.SelectNodeById("products").Value;
            Assert.That(products.ControllerName, Is.EqualTo("Product"));
            Assert.That(products.ActionName, Is.EqualTo("List"));
            Assert.That(products.RouteValues["area"], Is.EqualTo("Admin"));
            Assert.That(products.PermissionNames, Is.EqualTo("catalog.product"));
            Assert.That(products.ResKey, Is.EqualTo("Admin.Catalog.Products.Manage"));
            Assert.That(products.Icon, Is.EqualTo("fa fa-cube"));
            Assert.That(products.Text, Is.EqualTo("Manage products"));
            Assert.That(products.Visible, Is.True);
            // Known Telerik attributes are properties, not attributes.
            Assert.That(products.Attributes.ContainsKey("controller"), Is.False);

            // A dropdown node has no route; a group header has no route either.
            var catalog = root.SelectNodeById("catalog");
            Assert.That(catalog.Value.ControllerName, Is.Null);
            Assert.That(catalog.Children.Select(x => x.Value.Id), Does.Contain("categories-list"));
            Assert.That(root.SelectNodeById("attributes-header").Value.IsGroupHeader, Is.True);
        }
    }
}
