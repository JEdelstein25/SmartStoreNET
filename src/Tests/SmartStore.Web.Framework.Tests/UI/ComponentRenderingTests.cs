using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.UI
{
    /// <summary>
    /// Renders components through the <c>Html.SmartStore()</c> factory of an <see cref="IHtmlHelper"/> inside a request,
    /// so that URLs come from endpoint routing and renderers from the request services, as in a view.
    /// </summary>
    [TestFixture]
    public class ComponentRenderingTests
    {
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = TestContext.CurrentContext.TestDirectory
            });
            builder.WebHost.UseTestServer();

            // Returns the resource key, so the pager's button texts show which resource they come from.
            var localization = new Mock<ILocalizationService>();
            localization
                .Setup(x => x.GetResource(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((string key, int _, bool _, string _, bool _) => key);

            builder.Services.AddSingleton(localization.Object);
            builder.Services.AddTransient<ComponentRenderer<TabStrip>, TabStripRenderer>();
            builder.Services.AddTransient<ComponentRenderer<Pager>, PagerRenderer>();
            builder.Services.AddControllersWithViews().AddApplicationPart(typeof(ComponentRenderingTests).Assembly);

            _app = builder.Build();
            _app.MapControllerRoute("default", "{controller}/{action}");
            await _app.StartAsync();

            _client = _app.GetTestClient();
        }

        [OneTimeTearDown]
        public async Task TearDown()
        {
            _client?.Dispose();
            if (_app != null)
            {
                await _app.DisposeAsync();
            }
        }

        private async Task<string> Get(string url)
        {
            var response = await _client.GetAsync(url);
            var body = await response.Content.ReadAsStringAsync();

            Assert.That((int)response.StatusCode, Is.EqualTo(200), body);

            return body.Replace("\r\n", "\n");
        }

        [Test]
        public async Task TabStrip_renders_links_badges_ajax_tabs_and_panes()
        {
            var html = await Get("/ComponentsTest/TabStrip");

            var expected =
                "<div id=\"product-tabs\" class=\"tabbable\">" +
                "<ul class=\"nav nav-tabs\">" +
                "<li class=\"nav-item\"><a class=\"nav-link active\" href=\"#product-tabs-1\" data-toggle=\"tab\" data-loaded=\"true\"><span class=\"tab-caption\">General</span></a></li>" +
                "<li class=\"nav-item\"><a class=\"nav-link\" href=\"#product-tabs-2\" data-toggle=\"tab\" data-loaded=\"true\"><i class=\"fa fa-star\"></i><span class=\"tab-caption\">Reviews &amp; Q</span><span class=\"ml-2 badge badge-warning\">3</span></a></li>" +
                "<li class=\"nav-item\"><a class=\"nav-link\" href=\"#tab-ajax\" data-ajax-url=\"/ComponentsTest/Specs?id=7\" data-toggle=\"tab\"><span class=\"tab-caption\">Specs</span></a></li>" +
                "<li class=\"nav-item float-right\"><a class=\"nav-link\" href=\"/help\"><span class=\"tab-caption\">Help</span></a></li>" +
                "</ul>" +
                "<div class=\"tab-content\">" +
                "<div class=\"tab-pane fade show active\" role=\"tabpanel\" id=\"product-tabs-1\"><p>Info</p>\n</div>" +
                "<div class=\"tab-pane fade\" role=\"tabpanel\" id=\"product-tabs-2\"><p>R</p>\n</div>" +
                "<div class=\"tab-pane fade\" role=\"tabpanel\" id=\"tab-ajax\"></div>" +
                "<div class=\"tab-pane fade\" role=\"tabpanel\" id=\"product-tabs-4\"></div>" +
                "</div>" +
                "<input type='hidden' class='loaded-tab-name' name='LoadedTabs' value='#product-tabs-1' />\n" +
                "<input type='hidden' class='loaded-tab-name' name='LoadedTabs' value='#product-tabs-2' />\n" +
                "</div>";

            Assert.That(html, Is.EqualTo(expected));
        }

        [Test]
        public async Task Pager_renders_window_of_pages_with_ellipsis_and_keeps_the_query()
        {
            // Page 5 of 20: pages 1 to 8, an ellipsis, the last page, and previous/next.
            var html = await Get("/ComponentsTest/Pager?q=shoes");

            // GenerateUrl sets the page parameter before it copies the request's query (as in MVC 5).
            string Url(int page) => $"/ComponentsTest/Pager?i={page}&amp;q=shoes";
            string Page(int page, string cssClass = "page-item") =>
                $"<li class=\"{cssClass}\"><a href=\"{Url(page)}\" class=\"page-link\">{page}</a></li>";

            var expected =
                "<nav class=\"text-center\" id aria-label=\"Page navigation\">" +
                "<ul class=\"pagination justify-content-center\">" +
                $"<li class=\"page-item\"><a href=\"{Url(4)}\" title=\"Pager.Previous\" aria-label=\"Pager.Previous\" tab-index=\"-1\" rel=\"tooltip\" class=\"page-link page-nav\"><i class=\"fa fa-angle-left\"></i></a></li>" +
                Page(1) + Page(2) + Page(3) + Page(4) + Page(5, "active page-item") + Page(6) + Page(7) + Page(8) +
                "<li class=\"shrinked page-item\"><span class=\"page-link\">...</span></li>" +
                Page(20) +
                $"<li class=\"page-item\"><a href=\"{Url(6)}\" title=\"Pager.Next\" aria-label=\"Pager.Next\" tab-index=\"-1\" rel=\"tooltip\" class=\"page-link page-nav\"><i class=\"fa fa-angle-right\"></i></a></li>" +
                "</ul></nav>";

            Assert.That(html, Is.EqualTo(expected));
        }

        [Test]
        public async Task Pager_renders_nothing_for_a_single_page()
        {
            var html = await Get("/ComponentsTest/SinglePagePager");

            Assert.That(html, Is.Empty);
        }
    }

    public class ComponentsTestController : Controller
    {
        private IHtmlHelper<object> CreateHtmlHelper()
        {
            var html = HttpContext.RequestServices.GetRequiredService<IHtmlHelper<object>>();
            var viewContext = new ViewContext(ControllerContext, new NullView(), new ViewDataDictionary<object>(ViewData), TempData, TextWriter.Null, new HtmlHelperOptions());
            ((IViewContextAware)html).Contextualize(viewContext);

            return html;
        }

        public IActionResult TabStrip()
        {
            var html = CreateHtmlHelper();

            var markup = html.SmartStore().TabStrip()
                .Name("product-tabs")
                .SmartTabSelection(false)
                .Items(x =>
                {
                    x.Add().Text("General").Selected(true).Content("<p>Info</p>");
                    x.Add().Text("Reviews & Q").Icon("fa fa-star").Badge("3", BadgeStyle.Warning).Content("<p>R</p>");
                    x.Add().Name("tab-ajax").Text("Specs").Ajax().Action("Specs", "ComponentsTest", new { id = 7 });
                    x.Add().Text("Help").Url("~/help").Pull(TabPull.Right);
                })
                .ToHtmlString();

            return Content(markup);
        }

        public IActionResult Pager()
        {
            var markup = CreateHtmlHelper().SmartStore().Pager(4, 10, 200).ToHtmlString();
            return Content(markup);
        }

        public IActionResult SinglePagePager()
        {
            var markup = CreateHtmlHelper().SmartStore().Pager(0, 10, 7).ToHtmlString();
            return Content(markup);
        }

        public IActionResult Specs(int id) => Content(id.ToString());

        private class NullView : IView
        {
            public string Path => string.Empty;

            public Task RenderAsync(ViewContext context) => Task.CompletedTask;
        }
    }
}
