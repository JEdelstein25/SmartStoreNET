using System.IO;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.UI
{
    /// <summary>
    /// The grid client templates of <see cref="ScaffoldExtensions"/>. smartstore.grid.js HTML-encodes <c>&lt;#: x #&gt;</c>
    /// and writes <c>&lt;#= x #&gt;</c> raw, so every data field that lands in text or an attribute must use <c>&lt;#:</c>.
    /// </summary>
    [TestFixture]
    public class ScaffoldExtensionsTests
    {
        private IHtmlHelper<object> _html;

        [SetUp]
        public void SetUp()
        {
            var localization = new Mock<ILocalizationService>();
            localization
                .Setup(x => x.GetResource(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((string key, int _, bool _, string _, bool _) => key);

            var httpContext = new DefaultHttpContext
            {
                RequestServices = new ServiceCollection()
                    .AddSingleton<IUrlHelperFactory, UrlHelperFactory>()
                    .AddSingleton(localization.Object)
                    .BuildServiceProvider()
            };

            var viewContext = new ViewContext
            {
                HttpContext = httpContext,
                RouteData = new RouteData(),
                ActionDescriptor = new ActionDescriptor()
            };

            var html = new Mock<IHtmlHelper<object>>();
            html.SetupGet(x => x.ViewContext).Returns(viewContext);
            html.Setup(x => x.Encode(It.IsAny<string>())).Returns((string value) => HtmlEncoder.Default.Encode(value));
            _html = html.Object;
        }

        [Test]
        public void SymbolForBool_encodes_the_field()
        {
            Assert.That(_html.SymbolForBool("Published"), Is.EqualTo("<i class='fa fa-fw icon-active-<#: Published #>'></i>"));
        }

        [Test]
        public void LabeledProductName_with_link_encodes_name_and_type_but_keeps_the_numeric_id_raw()
        {
            var template = _html.LabeledProductName("Id", "Name");

            Assert.That(template, Does.Contain("<a href=\"/Admin/Product/Edit/<#= Id #>\"><#: Name #></a>"));
            Assert.That(template, Does.Contain("<span class='badge badge-<#: ProductTypeLabelHint #> mr-1'><#: ProductTypeName #></span>"));
            Assert.That(template.Replace("<#= Id #>", string.Empty), Does.Not.Contain("<#="));
        }

        [Test]
        public void LabeledProductName_without_link_encodes_the_name()
        {
            var template = _html.LabeledProductName(null, "ProductName", "TypeName", "TypeHint");

            Assert.That(template, Does.Contain("<span><#: ProductName #></span>"));
            Assert.That(template, Does.Contain("badge-<#: TypeHint #> mr-1'><#: TypeName #></span>"));
            Assert.That(template, Does.Not.Contain("<#="));
        }

        [Test]
        public void Server_side_LabeledProductName_encodes_name_in_link_text_and_title_and_the_type_label()
        {
            var result = _html.LabeledProductName(7, "<b>Bob's</b>", "<i>Simple</i>", "x' onmouseover='alert(1)");

            using var writer = new StringWriter();
            result.WriteTo(writer, HtmlEncoder.Default);

            Assert.That(writer.ToString(), Is.EqualTo(
                "<span class='badge badge-x&#x27; onmouseover=&#x27;alert(1) mr-1'>&lt;i&gt;Simple&lt;/i&gt;</span>" +
                "<a href=\"/Admin/Product/Edit/7\" title='&lt;b&gt;Bob&#x27;s&lt;/b&gt;'>&lt;b&gt;Bob&#x27;s&lt;/b&gt;</a>"));
        }

        [Test]
        public void LabeledOrderNumber_encodes_the_order_number()
        {
            var template = _html.LabeledOrderNumber();

            Assert.That(template, Does.Contain("<a href=\"/Admin/Order/Edit/<#= Id #>\"><#: OrderNumber #></a>"));
            Assert.That(template.Replace("<#= Id #>", string.Empty), Does.Not.Contain("<#="));
        }
    }
}
