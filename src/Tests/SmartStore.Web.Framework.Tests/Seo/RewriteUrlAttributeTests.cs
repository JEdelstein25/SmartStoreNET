using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Security;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Stores;
using SmartStore.Web.Framework.Seo;

namespace SmartStore.Web.Framework.Tests.Seo
{
    [TestFixture]
    public class RewriteUrlAttributeTests
    {
        [OneTimeSetUp]
        public void SetUp()
        {
            // The filter does nothing before the shop is installed.
            // DatabaseIsInstalled() caches its answer; an earlier fixture may have cached "not installed".
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore";
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            DataSettings.Reload();
        }

        [Test]
        public void Can_enforce_Ssl_Www()
        {
            var store = new Store
            {
                SslEnabled = true,
                ForceSslForAllPages = true,
                Url = "http://www.shop.com"
            };

            var attr = CreateRewriteUrlAttribute(store, "http://shop.com", CanonicalHostNameRule.RequireWww, out var context);

            attr.OnAuthorization(context);
            var result = context.Result as RedirectResult;

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Url, Does.StartWith("https://www.shop.com"));
        }

        [Test]
        public void Can_enforce_Ssl()
        {
            var store = new Store
            {
                SslEnabled = true,
                ForceSslForAllPages = true,
                Url = "http://www.shop.com"
            };

            var attr = CreateRewriteUrlAttribute(store, "http://shop.com", CanonicalHostNameRule.NoRule, out var context);

            attr.OnAuthorization(context);
            var result = context.Result as RedirectResult;

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Url, Does.StartWith("https://shop.com"));
        }

        [Test]
        public void Can_enforce_Www()
        {
            var store = new Store { Url = "http://www.shop.com" };

            var attr = CreateRewriteUrlAttribute(store, "http://shop.com", CanonicalHostNameRule.RequireWww, out var context);

            attr.OnAuthorization(context);
            var result = context.Result as RedirectResult;

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Url, Does.StartWith("http://www.shop.com"));
        }

        [Test]
        public void Can_omit_Www()
        {
            var store = new Store { Url = "http://www.shop.com" };

            var attr = CreateRewriteUrlAttribute(store, "http://www.shop.com", CanonicalHostNameRule.OmitWww, out var context);

            attr.OnAuthorization(context);
            var result = context.Result as RedirectResult;

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Url, Does.StartWith("http://shop.com"));
        }

        [Test]
        public void Can_enforce_NonSsl()
        {
            var store = new Store
            {
                SslEnabled = false,
                ForceSslForAllPages = false,
                Url = "http://www.shop.com"
            };

            var attr = CreateRewriteUrlAttribute(store, "https://www.shop.com", CanonicalHostNameRule.NoRule, out var context);
            attr.SslRequirement = SslRequirement.No;

            attr.OnAuthorization(context);
            var result = context.Result as RedirectResult;

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Url, Does.StartWith("http://www.shop.com"));
        }

        [Test]
        public void Can_retain_Ssl_Www()
        {
            var store = new Store
            {
                SslEnabled = true,
                ForceSslForAllPages = true,
                Url = "https://www.shop.com"
            };

            var attr = CreateRewriteUrlAttribute(store, "https://www.shop.com", CanonicalHostNameRule.RequireWww, out var context);

            attr.OnAuthorization(context);

            Assert.That(context.Result, Is.Null);
        }

        [Test]
        public void Can_lowercase_path_and_keep_query()
        {
            var store = new Store { Url = "http://www.shop.com" };

            var attr = CreateRewriteUrlAttribute(store, "http://www.shop.com/Some-Slug?Q=A", CanonicalHostNameRule.NoRule, out var context);
            attr.SslRequirement = SslRequirement.Retain;

            attr.OnAuthorization(context);
            var result = context.Result as RedirectResult;

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Url, Is.EqualTo("http://www.shop.com/some-slug?Q=A"));
        }

        private RewriteUrlAttribute CreateRewriteUrlAttribute(
            Store store,
            string requestUrl,
            CanonicalHostNameRule rule,
            out AuthorizationFilterContext filterContext)
        {
            var attr = new RewriteUrlAttribute(SslRequirement.Yes)
            {
                SeoSettings = new Lazy<SeoSettings>(() => new SeoSettings
                {
                    CanonicalHostNameRule = rule
                }),
                SecuritySettings = new Lazy<SecuritySettings>(() => new SecuritySettings
                {
                    UseSslOnLocalhost = true
                })
            };

            var storeContext = new Mock<IStoreContext>();
            storeContext.SetupGet(x => x.CurrentStore).Returns(store);
            attr.StoreContext = new Lazy<IStoreContext>(() => storeContext.Object);

            attr.WorkContext = new Lazy<IWorkContext>(() => new Mock<IWorkContext>().Object);

            var uri = new Uri(requestUrl);
            var httpContext = new DefaultHttpContext();
            httpContext.Request.Method = "GET";
            httpContext.Request.Scheme = uri.Scheme;
            httpContext.Request.Host = new HostString(uri.Host);
            httpContext.Request.Path = uri.AbsolutePath;
            httpContext.Request.QueryString = new QueryString(uri.Query);

            var isHttps = uri.Scheme == "https";
            string secureUrl = isHttps ? requestUrl : requestUrl.Replace("http:", "https:");
            string nonSecureUrl = isHttps ? requestUrl.Replace("https:", "http:") : requestUrl;

            var webHelper = new Mock<IWebHelper>();
            webHelper.Setup(x => x.IsCurrentConnectionSecured()).Returns(isHttps);
            webHelper.Setup(x => x.GetThisPageUrl(true, true)).Returns(secureUrl);
            webHelper.Setup(x => x.GetThisPageUrl(true, false)).Returns(nonSecureUrl);
            attr.WebHelper = new Lazy<IWebHelper>(() => webHelper.Object);

            filterContext = new AuthorizationFilterContext(
                new ActionContext(httpContext, new RouteData(), new ActionDescriptor()),
                Array.Empty<IFilterMetadata>());

            return attr;
        }
    }
}
