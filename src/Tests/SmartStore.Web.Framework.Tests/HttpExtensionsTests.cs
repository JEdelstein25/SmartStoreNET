using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using NUnit.Framework;

namespace SmartStore.Web.Framework.Tests
{
    [TestFixture]
    public class HttpExtensionsTests
    {
        [TestCase("/admin", true)]
        [TestCase("/Admin/Product/List", true)]
        [TestCase("/administration/", true)]
        [TestCase("/adminfoo/bar", false)]
        [TestCase("/en/admin-guide", false)]
        [TestCase("/", false)]
        public void IsAdminArea_uses_path_when_no_area_route_value(string path, bool expected)
        {
            var context = new DefaultHttpContext();
            context.Request.Path = path;

            Assert.That(context.Request.IsAdminArea(), Is.EqualTo(expected));
        }

        [Test]
        public void IsAdminArea_prefers_area_route_value_over_path()
        {
            var context = new DefaultHttpContext();
            context.Request.Path = "/admin/x";
            context.Request.RouteValues["area"] = "SmartStore.PayPal";

            Assert.That(context.Request.IsAdminArea(), Is.False);
            Assert.That(context.Request.IsPublicArea(), Is.False);
        }

        [Test]
        public void Preview_mode_values_round_trip_through_the_cookie()
        {
            // First request sets two overrides; one value needs escaping.
            var first = new DefaultHttpContext();
            first.SetPreviewModeValue("OverriddenStoreId", "2");
            first.SetPreviewModeValue("OverriddenThemeName", "Flex & Co=1");

            var setCookie = SetCookieHeaderValue.ParseList(first.Response.Headers.SetCookie.ToArray())
                .Last(x => x.Name == "sm.PreviewModeOverrides");
            Assert.That(setCookie.HttpOnly, Is.True);
            Assert.That(setCookie.Expires, Is.Not.Null);

            // Next request sends the cookie back.
            var second = new DefaultHttpContext();
            second.Request.Headers.Cookie = new CookieHeaderValue(setCookie.Name, setCookie.Value).ToString();

            Assert.That(second.GetPreviewModeValue("OverriddenStoreId"), Is.EqualTo("2"));
            Assert.That(second.GetPreviewModeValue("OverriddenThemeName"), Is.EqualTo("Flex & Co=1"));

            // Removing the last value deletes the cookie.
            second.SetPreviewModeValue("OverriddenStoreId", null);
            second.SetPreviewModeValue("OverriddenThemeName", null);
            var deleted = SetCookieHeaderValue.ParseList(second.Response.Headers.SetCookie.ToArray())
                .Last(x => x.Name == "sm.PreviewModeOverrides");
            Assert.That(deleted.Value.ToString(), Is.Empty);
            Assert.That(second.GetPreviewModeValue("OverriddenStoreId"), Is.Null);
        }
    }
}
