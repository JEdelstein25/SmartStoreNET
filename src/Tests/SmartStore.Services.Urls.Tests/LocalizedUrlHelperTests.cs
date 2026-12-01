using Microsoft.AspNetCore.Http;
using NUnit.Framework;
using SmartStore.Services.Localization;

namespace SmartStore.Services.Tests.Urls
{
    // Expected values follow System.Web: ApplicationPath, RawUrl and AppRelativeCurrentExecutionFilePath.
    [TestFixture]
    public class LocalizedUrlHelperTests
    {
        private static HttpRequest CreateRequest(string pathBase, string path, string query = null)
        {
            var httpContext = new DefaultHttpContext();
            httpContext.Request.PathBase = new PathString(pathBase);
            httpContext.Request.Path = new PathString(path);
            if (query != null)
            {
                httpContext.Request.QueryString = new QueryString(query);
            }

            return httpContext.Request;
        }

        [TestCase("", "/")]
        [TestCase("/shop", "/shop")]
        public void ApplicationPath_is_path_base_or_root(string pathBase, string expected)
        {
            Assert.That(LocalizedUrlHelper.GetApplicationPath(CreateRequest(pathBase, "/de/notebooks")), Is.EqualTo(expected));
        }

        [Test]
        public void Raw_url_keeps_query_and_drops_path_base()
        {
            var helper = new LocalizedUrlHelper(CreateRequest("/shop", "/de/notebooks", "?i=2&m=3"), true);

            Assert.That(helper.ApplicationPath, Is.EqualTo("/shop"));
            Assert.That(helper.RelativePath, Is.EqualTo("de/notebooks?i=2&m=3"));
            Assert.That(helper.IsLocalizedUrl(out var seoCode), Is.True);
            Assert.That(seoCode, Is.EqualTo("de"));
            Assert.That(helper.StripSeoCode(), Is.EqualTo("notebooks?i=2&m=3"));
            Assert.That(helper.GetAbsolutePath(), Is.EqualTo("/shop/notebooks?i=2&m=3"));
        }

        [Test]
        public void Path_without_raw_url_ignores_query()
        {
            var helper = new LocalizedUrlHelper(CreateRequest("", "/en/apple-ipad", "?x=1"));

            Assert.That(helper.ApplicationPath, Is.EqualTo("/"));
            Assert.That(helper.RelativePath, Is.EqualTo("en/apple-ipad"));
        }

        [Test]
        public void Root_url_is_not_localized()
        {
            var helper = new LocalizedUrlHelper(CreateRequest("", "/"), true);

            Assert.That(helper.RelativePath, Is.EqualTo(""));
            Assert.That(helper.IsLocalizedUrl(), Is.False);
            Assert.That(helper.PrependSeoCode("de"), Is.EqualTo("de"));
            Assert.That(helper.GetAbsolutePath(), Is.EqualTo("/de"));
        }

        // ProductUrlHelper.GetAbsoluteProductUrl builds the localized product path this way.
        [TestCase("/", "/de/apple-ipad")]
        [TestCase("/shop", "/shop/de/apple-ipad")]
        public void Product_path_gets_seo_code_prefix(string applicationPath, string expected)
        {
            var helper = new LocalizedUrlHelper(applicationPath, "apple-ipad", false);
            helper.PrependSeoCode("de", true);

            Assert.That(helper.GetAbsolutePath(), Is.EqualTo(expected));
        }

        [Test]
        public void Safe_prepend_replaces_existing_seo_code()
        {
            var helper = new LocalizedUrlHelper("/", "en/apple-ipad", false);

            Assert.That(helper.PrependSeoCode("de", true), Is.EqualTo("de/apple-ipad"));
        }
    }
}
