using NUnit.Framework;
using SmartStore.Collections;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Services.Catalog;
using SmartStore.Tests;

namespace SmartStore.Services.Tests.Catalog
{
    [TestFixture]
    public class CategoryPathTests
    {
        // The default separator is " » " (U+00BB), written as an escape so this test does not
        // depend on the encoding of its own source file. A Latin-1 CategoryService.cs or
        // ICategoryService.cs compiles the literal to U+FFFD under the SDK.
        private const string Separator = " \u00BB ";

        private static TreeNode<ICategoryNode> BuildLeaf()
        {
            var root = new TreeNode<ICategoryNode>(new CategoryNode { Id = 0, Name = "root" });
            var parent = root.Append(new CategoryNode { Id = 1, Name = "Books" });
            return parent.Append(new CategoryNode { Id = 2, ParentCategoryId = 1, Name = "Fiction" });
        }

        private static CategoryService CreateService()
            => new CategoryService(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

        [Test]
        public void Default_separator_of_the_service_is_a_right_angle_quote()
        {
            CreateService().GetCategoryPath(BuildLeaf()).ShouldEqual("Books" + Separator + "Fiction");
        }

        [Test]
        public void Default_separator_of_the_interface_is_a_right_angle_quote()
        {
            ICategoryService service = CreateService();
            service.GetCategoryPath(BuildLeaf()).ShouldEqual("Books" + Separator + "Fiction");
        }
    }
}
