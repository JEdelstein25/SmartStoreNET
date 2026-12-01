using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;
using Moq;
using NUnit.Framework;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Core.IO;
using SmartStore.Core.Localization;
using SmartStore.Core.Themes;
using SmartStore.Services;
using SmartStore.Templating;
using SmartStore.Templating.Liquid;
using SmartStore.Tests;

namespace SmartStore.Web.Framework.Tests.Templating
{
    [TestFixture]
    public class LiquidTemplateTests
    {
        private ITemplateEngine _engine;
        private IFormatProvider _deCulture;
        private IFormatProvider _enCulture;

        [SetUp]
        public virtual void SetUp()
        {
            var services = new Work<ICommonServices>(x => new MockCommonServices());
            var localizer = new Work<LocalizerEx>(x => NullLocalizer.InstanceEx);
            var themeContext = new Work<IThemeContext>(x => Mock.Of<IThemeContext>());

            _deCulture = CultureInfo.GetCultureInfo("de-DE");
            _enCulture = CultureInfo.GetCultureInfo("en-US");
            _engine = new LiquidTemplateEngine(services, null, new MemoryCache(new MemoryCacheOptions()), themeContext, localizer);
        }

        [Test]
        public void CanRenderAnonymousObject()
        {
            var now = DateTime.UtcNow;
            var data = new
            {
                FirstName = "John",
                LastName = "Doe",
                Audit = new { CreatedOn = DateTime.UtcNow }
            };
            var result = Render("Hello {{LastName}}, {{FirstName}}", data);
            Assert.That(result, Is.EqualTo("Hello Doe, John"));

            result = Render("{{FirstName}} {{LastName}} created on {{Audit.CreatedOn}}", data);
            Assert.That(result, Is.EqualTo($"John Doe created on {now.ToString(_enCulture)}"));

            result = Render("{{FirstName}} {{LastName}} created on {{Audit.CreatedOn}}", _deCulture, data);
            Assert.That(result, Is.EqualTo($"John Doe created on {now.ToString(_deCulture)}"));
        }

        [Test]
        public void CanRenderPoco()
        {
            var now = DateTime.UtcNow;
            var product = new Product
            {
                Name = "TV",
                Price = (decimal)9999.99,
                Discounts = new[] { "Sales", "Special" },
                Variants = new List<Variant> { new Variant { Name = "red" }, new Variant { Name = "blue" } }
            };

            var result = Render("{{Name}} has {{Discounts.size}} discounts, first name is '{{ Discounts[0] }}'. First Variant: {{ Variants.first.Name }}", product);
            Assert.That(result, Is.EqualTo("TV has 2 discounts, first name is 'Sales'. First Variant: red"));

            result = Render("{{product.Variants.size}} variants: {% for v in product.Variants %}{{ v.Name }}{% endfor %}", new { product = product });
            Assert.That(result, Is.EqualTo("2 variants: redblue"));
        }

        [Test]
        public void CanRenderHybridExpando()
        {
            var now = DateTime.UtcNow;
            var order = new Order
            {
                BillingAddress = new Address { FirstName = "John", LastName = "Doe" },
                Customer = new Customer { Email = "doe@john.com" },
                OrderTotal = (decimal)9999.99
            };

            var product1 = new SmartStore.Core.Domain.Catalog.Product { Name = "TV" };
            var product2 = new SmartStore.Core.Domain.Catalog.Product { Name = "Shoe" };
            order.OrderItems.Add(new OrderItem { Quantity = 2, Product = product1, PriceInclTax = 5000 });
            order.OrderItems.Add(new OrderItem { Quantity = 3, Product = product2, PriceInclTax = (decimal)4999.99 });

            var data = new HybridExpando();
            var orderExpando = new HybridExpando(order);
            data["Order"] = new HybridExpando(order);
            orderExpando["Custom"] = "Custom";

            var result = Render("{{ Order.OrderItems.size }} items, total: {{ Order.OrderTotal }} EUR", _deCulture, data);
            Assert.That(result, Is.EqualTo("2 items, total: 9999,99 EUR"));

            result = Render("{% for item in Order.OrderItems %}<div>{{ item.Quantity }}x{{ item.Product.Name | Upcase }}</div>{% endfor %}", _deCulture, data);
            Assert.That(result, Is.EqualTo("<div>2xTV</div><div>3xSHOE</div>"));

            result = Render("{% for item in Order.OrderItems %}{{ forloop.rindex }}{% unless forloop.last %}-{% endunless %}{% endfor %}", _deCulture, data);
            Assert.That(result, Is.EqualTo("2-1"));
        }

        [Test]
        public void IncludedPartialIsCachedUntilItsChangeTokenFires()
        {
            var partialSource = "Hi {{ Name }}";
            var cts = new CancellationTokenSource();

            var vpp = new Mock<IVirtualPathProvider>();
            vpp.Setup(x => x.ToAppRelative(It.IsAny<string>())).Returns<string>(x => x);
            vpp.Setup(x => x.FileExists("~/Partial.liquid")).Returns(true);
            vpp.Setup(x => x.OpenFile("~/Partial.liquid")).Returns(() => new MemoryStream(Encoding.UTF8.GetBytes(partialSource)));
            vpp.Setup(x => x.GetChangeToken("~/Partial.liquid", It.IsAny<IEnumerable<string>>())).Returns(() => new CancellationChangeToken(cts.Token));

            _engine = new LiquidTemplateEngine(
                new Work<ICommonServices>(x => new MockCommonServices()),
                vpp.Object,
                new MemoryCache(new MemoryCacheOptions()),
                new Work<IThemeContext>(x => Mock.Of<IThemeContext>()),
                new Work<LocalizerEx>(x => NullLocalizer.InstanceEx));

            var data = new { Name = "John" };
            var template = "[{% include '~/Partial' %}]";

            Assert.That(Render(template, data), Is.EqualTo("[Hi John]"));

            // Changed file without a change notification: the parsed partial comes from the cache.
            partialSource = "Bye {{ Name }}";
            Assert.That(Render(template, data), Is.EqualTo("[Hi John]"));

            // The change token fires: the partial is read and parsed again.
            cts.Cancel();
            Assert.That(Render(template, data), Is.EqualTo("[Bye John]"));
            vpp.Verify(x => x.OpenFile("~/Partial.liquid"), Times.Exactly(2));
        }

        private string Render(string template, object data)
        {
            return Render(template, _enCulture, data);
        }

        private string Render(string template, IFormatProvider formatProvider, object data)
        {
            var tpl = _engine.Compile(template);
            return tpl.Render(data, formatProvider);
        }
    }

    public class Product
    {
        public string Name { get; set; }
        public decimal Price { get; set; }
        public string[] Discounts { get; set; }
        public ICollection<Variant> Variants { get; set; }
    }

    public class Variant
    {
        public string Name { get; set; }
    }
}
