using Microsoft.AspNetCore.Http;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Search;
using SmartStore.Core.Search.Facets;
using SmartStore.Services.Search.Extensions;
using SmartStore.Services.Search.Modelling;

namespace SmartStore.Services.Tests.Urls
{
    [TestFixture]
    public class FacetUrlHelperTests
    {
        private HttpContextAccessor _accessor;
        private Mock<ICatalogSearchQueryAliasMapper> _catalogAliasMapper;

        [SetUp]
        public void SetUp()
        {
            var httpContext = new DefaultHttpContext();
            httpContext.Request.PathBase = new PathString("/shop");
            httpContext.Request.Path = new PathString("/de/notebooks");
            httpContext.Request.QueryString = new QueryString("?m=3&i=2");

            // QueryString.CurrentUnvalidated reads the ambient HttpContext.
            _accessor = new HttpContextAccessor { HttpContext = httpContext };
            _catalogAliasMapper = new Mock<ICatalogSearchQueryAliasMapper>();
        }

        [TearDown]
        public void TearDown()
        {
            _accessor.HttpContext = null;
        }

        private FacetUrlHelper CreateHelper()
        {
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingLanguage).Returns(new Language { Id = 1 });

            return new FacetUrlHelper(_catalogAliasMapper.Object, new Mock<IForumSearchQueryAliasMapper>().Object, workContext.Object, _accessor);
        }

        private static Facet CreateFacet(string groupKey, bool isMultiSelect, int value, int parentId = 0, bool selected = false)
        {
            var facet = new Facet(new FacetValue(value, IndexTypeCode.Int32) { ParentId = parentId, IsSelected = selected });
            new FacetGroup("Catalog", groupKey, "Label", isMultiSelect, false, 0, new[] { facet });
            return facet;
        }

        [Test]
        public void Add_brand_appends_value_and_drops_page_index()
        {
            var url = CreateHelper().Add(CreateFacet("manufacturerid", true, 5));

            Assert.That(url, Is.EqualTo("/shop/de/notebooks?m=3,5"));
        }

        [Test]
        public void Toggle_selected_brand_removes_it()
        {
            var url = CreateHelper().Toggle(CreateFacet("manufacturerid", true, 3, selected: true));

            Assert.That(url, Is.EqualTo("/shop/de/notebooks"));
        }

        [Test]
        public void Add_category_without_multi_select_replaces_nothing_else()
        {
            var url = CreateHelper().Add(CreateFacet("categoryid", false, 12));

            Assert.That(url, Is.EqualTo("/shop/de/notebooks?m=3&c=12"));
        }

        [Test]
        public void Add_attribute_uses_aliases()
        {
            _catalogAliasMapper.Setup(x => x.GetAttributeAliasById(8, 1)).Returns("color");
            _catalogAliasMapper.Setup(x => x.GetAttributeOptionAliasById(21, 1)).Returns("red");

            var url = CreateHelper().Add(CreateFacet("attrid8", true, 21, parentId: 8));

            Assert.That(url, Is.EqualTo("/shop/de/notebooks?m=3&color=red"));
        }

        [Test]
        public void Add_attribute_without_aliases_uses_ids()
        {
            var url = CreateHelper().Add(CreateFacet("attrid8", true, 21, parentId: 8));

            Assert.That(url, Is.EqualTo("/shop/de/notebooks?m=3&attr8=opt21"));
        }
    }
}
