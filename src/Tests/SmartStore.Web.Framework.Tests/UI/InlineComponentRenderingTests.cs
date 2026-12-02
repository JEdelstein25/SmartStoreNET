using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.UI
{
    /// <summary>
    /// Renders UI/App/Views/InlineComponents/*.cshtml, which call a component builder's <c>Render()</c> in a code block,
    /// as Admin and storefront views do. The test server, like Kestrel, disallows synchronous I/O.
    /// </summary>
    [TestFixture]
    public class InlineComponentRenderingTests
    {
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "UI", "App"),
                // Runtime compilation takes its references from the application's dependency context.
                ApplicationName = typeof(InlineComponentRenderingTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer(x => x.AllowSynchronousIO = false);

            var localization = new Mock<ILocalizationService>();
            localization
                .Setup(x => x.GetResource(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((string key, int _, bool _, string _, bool _) => key);

            builder.Services.AddSingleton(localization.Object);
            builder.Services.AddTransient<ComponentRenderer<Window>, WindowRenderer>();
            builder.Services.AddTransient<ComponentRenderer<TabStrip>, TabStripRenderer>();
            builder.Services.AddTransient<ComponentRenderer<Pager>, PagerRenderer>();

#pragma warning disable ASPDEPR003 // Runtime compilation, as theme and plugin views use it (AddSmartStoreTheming).
            builder.Services.AddControllersWithViews()
                .AddApplicationPart(typeof(InlineComponentRenderingTests).Assembly)
                .AddRazorRuntimeCompilation();
#pragma warning restore ASPDEPR003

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
        public async Task Window_rendered_inline_writes_its_markup_in_place()
        {
            var html = await Get("/InlineComponents/Window");

            var before = html.IndexOf("<before></before>");
            var modal = html.IndexOf("<div id=\"inline-win\" class=\"modal fade\" role=\"dialog\"");
            var title = html.IndexOf("<h5 class='modal-title' id='inline-winLabel'>Inline</h5>");
            var body = html.IndexOf("<div class=\"modal-body\"><p class=\"win-body\">inline body</p></div>");
            var after = html.IndexOf("<after></after>");

            Assert.Multiple(() =>
            {
                Assert.That(before, Is.GreaterThanOrEqualTo(0), html);
                Assert.That(modal, Is.GreaterThan(before), html);
                Assert.That(title, Is.GreaterThan(modal), html);
                Assert.That(body, Is.GreaterThan(title), html);
                Assert.That(after, Is.GreaterThan(body), html);
                Assert.That(Regex.Matches(html, "id=\"inline-win\"").Count, Is.EqualTo(1), html);
            });
        }

        [Test]
        public async Task Window_rendered_at_page_end_moves_to_the_end_zone()
        {
            var html = await Get("/InlineComponents/PageEnd");

            Assert.Multiple(() =>
            {
                Assert.That(html, Does.StartWith("<main></main>"), html);
                Assert.That(html, Does.Match("(?s)<footer><div id=\"end-win\" class=\"modal fade\"[^>]*>.*<p class=\"win-body\">at the end</p>.*</footer>"));
            });
        }

        [Test]
        public async Task TabStrip_Pager_and_view_based_components_render_inline()
        {
            var html = await Get("/InlineComponents/Others");

            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Contain(
                    "<tabs><div id=\"tabs\" class=\"tabbable\"><ul class=\"nav nav-tabs\">" +
                    "<li class=\"nav-item\"><a class=\"nav-link active\" href=\"#tabs-1\" data-toggle=\"tab\" data-loaded=\"true\"><span class=\"tab-caption\">General</span></a></li>"));
                Assert.That(html, Does.Contain("<div class=\"tab-pane fade show active\" role=\"tabpanel\" id=\"tabs-1\"><p>Info</p>\n</div>"));
                Assert.That(html, Does.Match("(?s)<pager><nav class=\"text-center\" id aria-label=\"Page navigation\">.*<li class=\"active page-item\"><a href=\"/InlineComponents/Others\\?i=5\" class=\"page-link\">5</a></li>.*</nav></pager>"));
                Assert.That(html, Does.Contain("<viewbased><div class=\"view-based\">vb-win</div>"));
            });
        }

        [Test]
        public async Task Component_written_with_an_expression_renders_before_the_rest_of_the_page()
        {
            // As in MVC 5: a component's view runs where @(...) writes it, so the script parts it adds
            // (FileUploader's ~/bundles/fileuploader) are there when the layout renders the scripts.
            var html = await Get("/InlineComponents/Written");

            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Contain("<viewbased><div class=\"view-based\">written-win</div>"));
                Assert.That(html, Does.Contain("<after>written-win</after>"));
            });
        }

        [Test]
        public async Task Helper_renders_a_view_method_with_markup_where_its_content_is_written()
        {
            // The methods' indentation is written too.
            var html = Regex.Replace(await Get("/InlineComponents/Helpers"), ">\\s+<", "><");

            var info = html.IndexOf("<div class=\"tab-pane fade show active\" role=\"tabpanel\" id=\"helper-tabs-1\"><table><tr><td>a &amp; b</td></tr></table>");
            var big = html.IndexOf("<div class=\"tab-pane fade\" role=\"tabpanel\" id=\"helper-tabs-2\"><p class=\"big\">" + new string('x', 40000) + "</p>");
            var after = html.IndexOf("<after></after>");

            Assert.Multiple(() =>
            {
                Assert.That(info, Is.GreaterThan(0), html.Length > 3000 ? html.Substring(0, 3000) : html);
                Assert.That(big, Is.GreaterThan(info));
                Assert.That(after, Is.GreaterThan(big));
                Assert.That(Regex.Matches(html, "<td>a &amp; b</td>").Count, Is.EqualTo(1), "rendered once, in the tab");
            });
        }
    }

    public class InlineComponentsController : Controller
    {
        public IActionResult Helpers() => View();

        public IActionResult Window() => View();

        public IActionResult PageEnd() => View();

        public IActionResult Others() => View();

        public IActionResult Written() => View();
    }
}
