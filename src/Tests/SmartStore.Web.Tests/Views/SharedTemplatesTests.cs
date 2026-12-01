using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Autofac;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Razor.RuntimeCompilation;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Events;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Localization;
using SmartStore.Core.Themes;
using SmartStore.Services;
using SmartStore.Services.Cms;
using SmartStore.Services.Localization;
using SmartStore.Services.Media;
using SmartStore.Services.Media.Imaging;
using SmartStore.Web.Framework.Bundling;
using SmartStore.Web.Framework.Theming;
using SmartStore.Web.Framework.UI;
using SmartStore.Web.Models.Catalog;
using SmartStore.Web.Models.Topics;

namespace SmartStore.Web.Tests.Views
{
    /// <summary>
    /// Renders every view in SmartStore.Web's Views/Shared/EditorTemplates, DisplayTemplates and Components from the
    /// source folder, compiled at runtime with the app's _ViewImports (WebViewPage), as the host serves them.
    /// Guards against views that use MVC 5 APIs Razor on ASP.NET Core no longer has (#227, #235, #239).
    /// Also renders app pages whose layouts are found by name, as the host's view location expander finds them (#253).
    /// </summary>
    [TestFixture]
    public class SharedTemplatesTests
    {
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;
        private IEngine _previousEngine;

        private static string WebProjectDir
        {
            get
            {
                var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Presentation", "SmartStore.Web")))
                {
                    dir = dir.Parent;
                }

                Assert.That(dir, Is.Not.Null, "repository root above the test directory");
                return Path.Combine(dir.FullName, "src", "Presentation", "SmartStore.Web");
            }
        }

        [OneTimeSetUp]
        public async Task SetUp()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = Environments.Development,
                ContentRootPath = TestContext.CurrentContext.TestDirectory,
                // Runtime compilation takes its references from the application's dependency context.
                ApplicationName = typeof(SharedTemplatesTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer();

            var language = new Language { LanguageCulture = "en-US", UniqueSeoCode = "en" };
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingLanguage).Returns(language);
            var storeContext = new Mock<IStoreContext>();
            storeContext.SetupGet(x => x.CurrentStore).Returns(new Store { Id = 1 });

            var linkResolver = new Mock<ILinkResolver>();
            linkResolver
                .Setup(x => x.Resolve(It.IsAny<string>(), null, 0, 0))
                .Returns((string expression, IEnumerable<SmartStore.Core.Domain.Customers.CustomerRole> _, int _, int _) =>
                    new LinkResolverResult { Expression = expression, Type = LinkType.Url, Value = expression });

            // Returns no file, so the media editor renders its empty state; GetUrl serves the multi-file previews.
            var mediaService = new Mock<IMediaService>();
            mediaService
                .Setup(x => x.GetUrl(It.IsAny<MediaFileInfo>(), It.IsAny<ProcessImageQuery>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns("/media/preview.jpg?size=250");

            // ICommonServices.Resolve goes through its Autofac container.
            var container = new ContainerBuilder();
            container.RegisterInstance(linkResolver.Object).As<ILinkResolver>();
            container.RegisterInstance(new MediaSettings());

            var commonServices = new Mock<ICommonServices>();
            commonServices.SetupGet(x => x.WorkContext).Returns(workContext.Object);
            commonServices.SetupGet(x => x.StoreContext).Returns(storeContext.Object);
            commonServices.SetupGet(x => x.MediaService).Returns(mediaService.Object);
            commonServices.SetupGet(x => x.EventPublisher).Returns(Mock.Of<IEventPublisher>());
            commonServices.SetupGet(x => x.Container).Returns(container.Build());

            // FileUploader resolves the media service from the engine.
            _previousEngine = Singleton<IEngine>.Instance;
            var engine = new Mock<IEngine>();
            engine.Setup(x => x.Resolve<IMediaService>(It.IsAny<string>())).Returns(mediaService.Object);
            engine.Setup(x => x.Resolve<SeoSettings>(It.IsAny<string>())).Returns(new SeoSettings());
            EngineContext.Replace(engine.Object);

            Localizer localizer = (key, args) => new LocalizedString(key);
            var localization = new Mock<ILocalizationService>();
            localization
                .Setup(x => x.GetResource(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((string key, int _, bool _, string _, bool _) => key);

            var services = builder.Services;
            services.AddHttpContextAccessor();
            services.AddSingleton(workContext.Object);
            services.AddSingleton(storeContext.Object);
            services.AddSingleton(commonServices.Object);
            services.AddSingleton(localizer);
            services.AddSingleton(localization.Object);
            services.AddSingleton(Mock.Of<IWidgetSelector>());
            var mediaTypeResolver = new Mock<IMediaTypeResolver>();
            mediaTypeResolver.Setup(x => x.ParseTypeFilter(It.IsAny<string>())).Returns(new[] { "jpg", "png" });
            services.AddSingleton(mediaTypeResolver.Object);
            services.AddSingleton(Mock.Of<IThemeContext>());
            services.AddSingleton<BundleCollection>();
            services.AddScoped<IBundleBuilder, BundleBuilder>();
            services.AddScoped<IPageAssetsBuilder>(sp => new PageAssetsBuilder(
                new SeoSettings(),
                sp.GetRequiredService<IHttpContextAccessor>(),
                sp.GetRequiredService<IWebHostEnvironment>(),
                storeContext.Object,
                sp.GetRequiredService<IBundleBuilder>(),
                sp.GetRequiredService<BundleCollection>(),
                null));
            services.AddScoped(sp => new WebViewPageHelper
            {
                T = localizer,
                Services = commonServices.Object,
                LocalizationFileResolver = Mock.Of<ILocalizationFileResolver>(),
                LinkResolver = linkResolver.Object,
                ThemeContext = sp.GetRequiredService<IThemeContext>()
            });
            services.AddTransient<ComponentRenderer<NumericTextBox>, NumericTextBoxRenderer>();
            services.AddTransient<ComponentRenderer<Pager>, PagerRenderer>();

            services.AddControllersWithViews()
                .AddApplicationPart(typeof(SharedTemplatesTests).Assembly)
                .AddRazorRuntimeCompilation();

            // Layouts are found by name in Views/Shared/Layouts, as in the host.
            services.Configure<RazorViewEngineOptions>(o => o.ViewLocationExpanders.Add(new ThemeViewLocationExpander(new[] { "~/Plugins/" }, false)));

#pragma warning disable ASPDEPR003
            services.Configure<MvcRazorRuntimeCompilationOptions>(o =>
            {
                // The test pages, then the app's views and their _ViewImports, at the paths the host uses (/Views/...).
                o.FileProviders.Clear();
                o.FileProviders.Add(new PhysicalFileProvider(Path.Combine(TestContext.CurrentContext.TestDirectory, "Views", "App")));
                o.FileProviders.Add(new PhysicalFileProvider(WebProjectDir));
            });
#pragma warning restore ASPDEPR003

            _app = builder.Build();
            _app.MapControllerRoute("default", "{controller}/{action}");
            await _app.StartAsync();

            _client = _app.GetTestClient();
        }

        [OneTimeTearDown]
        public async Task TearDown()
        {
            EngineContext.Replace(_previousEngine);
            _client?.Dispose();
            if (_app != null)
            {
                await _app.DisposeAsync();
            }
        }

        private async Task<string> Get(string url)
        {
            var response = await _client.GetAsync(url);
            var html = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);
            return html;
        }

        [Test]
        public void Every_shared_template_and_component_view_is_covered()
        {
            var shared = Path.Combine(WebProjectDir, "Views", "Shared");
            string[] Views(string folder) => Directory.GetFiles(Path.Combine(shared, folder), "*.cshtml")
                .Select(Path.GetFileNameWithoutExtension)
                .OrderBy(x => x)
                .ToArray();

            Assert.Multiple(() =>
            {
                Assert.That(Views("EditorTemplates"), Is.SubsetOf(SharedTemplatesTestController.EditorCases.Values.Select(x => x.Template)),
                    "a new editor template needs a case in SharedTemplatesTestController.EditorCases");
                Assert.That(Views("DisplayTemplates"), Is.EquivalentTo(new[] { "DateTime" }));
                Assert.That(Views("Components"), Is.EquivalentTo(new[] { "EntityPicker", "FileUploader", "Product.List.Pager" }));
            });
        }

        public static IEnumerable<string> EditorCaseNames => SharedTemplatesTestController.EditorCases.Keys;

        [TestCaseSource(nameof(EditorCaseNames))]
        public async Task Editor_template_renders(string caseName)
        {
            var html = await Get("/SharedTemplatesTest/Editor?case=" + caseName);
            var expected = SharedTemplatesTestController.EditorCases[caseName].Expected;

            Assert.Multiple(() =>
            {
                foreach (var fragment in expected)
                {
                    Assert.That(html, Does.Contain(fragment), caseName);
                }
                Assert.That(html, Does.Not.Contain("telerik").IgnoreCase);
            });
        }

        [Test]
        public async Task DateTime_display_template_renders()
        {
            var html = await Get("/SharedTemplatesTest/Display");

            Assert.That(html.Trim(), Does.Contain("2026"));
        }

        [Test]
        public async Task EntityPicker_component_renders()
        {
            var html = await Get("/SharedTemplatesTest/EntityPicker");

            Assert.That(html, Does.Contain("id=\"test-picker\""));
            Assert.That(html, Does.Contain("$('#test-picker').entityPicker("));
        }

        [Test]
        public async Task Product_list_pager_component_renders_page_urls()
        {
            var html = await Get("/SharedTemplatesTest/Pager?q=shoes");

            Assert.That(html, Does.Contain("action=\"/SharedTemplatesTest/Pager?q=shoes\""));
            Assert.That(html, Does.Contain("<option value=\"/SharedTemplatesTest/Pager?i=5&amp;q=shoes\""));
            Assert.That(html, Does.Contain("Seite 4 von 10"));
        }

        [Test]
        public async Task Topic_opened_as_popup_renders_in_the_popup_layout()
        {
            var html = await Get("/LayoutsTest/PopupTopic");

            Assert.That(html, Does.Contain("<div id=\"popup-content\">"));
            Assert.That(html, Does.Contain("Conditions of use body"));
            Assert.That(html, Does.Contain("data-test-layout=\"_Document\""));
        }

        [Test]
        public async Task Store_closed_page_renders_in_the_off_layout()
        {
            var html = await Get("/LayoutsTest/StoreClosed");

            Assert.That(html, Does.Contain("data-test-layout=\"_Layout.Off\""));
            Assert.That(html, Does.Contain("store-closed-page"));
        }
    }

    /// <summary>Renders the app's own pages; the test folder stubs the layouts that need the database.</summary>
    public class LayoutsTestController : Controller
    {
        public IActionResult PopupTopic()
        {
            var language = new Language { Id = 1, LanguageCulture = "en-US", UniqueSeoCode = "en" };
            LocalizedValue<string> Value(string value) => new LocalizedValue<string>(value, language, language);

            ViewBag.IsPopup = true;
            return View("~/Views/Topic/TopicDetails.cshtml", new TopicModel
            {
                Id = 1,
                SeName = "conditionsofuse",
                TitleTag = "h1",
                Title = Value("Conditions of use"),
                Body = Value("<p>Conditions of use body</p>")
            });
        }

        public IActionResult StoreClosed() => View("~/Views/Home/StoreClosed.cshtml");
    }

    public class TemplatesTestModel
    {
        public bool Boolean { get; set; } = true;
        public bool? NullableBoolean { get; set; }
        public string ButtonType { get; set; } = "btn-primary";
        public byte Byte { get; set; } = 7;
        public string Color { get; set; } = "#ff0000";
        public DateTime? Date { get; set; } = new DateTime(2026, 12, 1, 13, 30, 0);
        public decimal Decimal { get; set; } = 1234.5m;
        public double Double { get; set; } = 2.5;
        public string Html { get; set; } = "<p>Hello</p>";
        public int Int32 { get; set; } = 42;
        public long Int64 { get; set; } = 9;
        public string Link { get; set; } = "https://example.com/a";
        public string Liquid { get; set; } = "{{ Customer.Name }}";
        public int? Media { get; set; } = 5;
        public ProductDetailsModel.AddToCartModel Qty { get; set; } = new ProductDetailsModel.AddToCartModel { EnteredQuantity = 2, MinOrderAmount = 1, MaxOrderAmount = 10, QuantityStep = 1 };
        public decimal Range { get; set; } = 30;
    }

    public class EditorCase
    {
        public string Property { get; set; }
        public string Template { get; set; }
        public object ViewData { get; set; }
        public string[] Expected { get; set; }
    }

    public class SharedTemplatesTestController : Controller
    {
        // Each case renders Html.Editor(Property, Template, ViewData) and checks fragments the template must produce.
        public static readonly Dictionary<string, EditorCase> EditorCases = new Dictionary<string, EditorCase>
        {
            ["Boolean"] = new EditorCase { Property = "Boolean", Template = "Boolean", Expected = new[] { "type=\"checkbox\"", "checked=\"checked\"" } },
            ["NullableBoolean"] = new EditorCase { Property = "NullableBoolean", Template = "Boolean", Expected = new[] { "tri-state", "<option selected=\"selected\" value=\"\">Common.Unspecified</option>" } },
            ["ButtonType"] = new EditorCase { Property = "ButtonType", Template = "ButtonType", Expected = new[] { "<option selected=\"selected\" value=\"btn-primary\">" } },
            ["Byte"] = new EditorCase { Property = "Byte", Template = "Byte", Expected = new[] { "type=\"number\"", "name=\"__Invariant\" value=\"Byte\"" } },
            ["Color"] = new EditorCase { Property = "Color", Template = "Color", Expected = new[] { "sm-colorbox", "value=\"#ff0000\"" } },
            ["DateTime"] = new EditorCase { Property = "Date", Template = "DateTime", Expected = new[] { "id=\"Date-parent\"", "data-target=\"#Date-parent\"", "data-format=\"L\"" } },
            ["DateTimeWithTime"] = new EditorCase
            {
                Property = "Date",
                Template = "DateTime",
                ViewData = new Dictionary<string, object> { ["pickTimeFieldIds"] = new List<string> { "Date" } },
                Expected = new[] { "id=\"Date-parent\"", "data-format=\"L LT\"" }
            },
            ["Decimal"] = new EditorCase { Property = "Decimal", Template = "Decimal", Expected = new[] { "type=\"number\"", "name=\"__Invariant\" value=\"Decimal\"" } },
            ["Double"] = new EditorCase { Property = "Double", Template = "Double", Expected = new[] { "type=\"number\"", "name=\"__Invariant\" value=\"Double\"" } },
            ["Html"] = new EditorCase { Property = "Html", Template = "Html", Expected = new[] { "summernote-editor", "data-target=\"#Html\"", "<p>Hello</p>", "data-file-manager-url=" } },
            ["HtmlNotLazy"] = new EditorCase { Property = "Html", Template = "Html", ViewData = new { lazy = false }, Expected = new[] { "$('#Html').summernote(" } },
            ["Int32"] = new EditorCase { Property = "Int32", Template = "Int32", Expected = new[] { "type=\"number\"", "name=\"__Invariant\" value=\"Int32\"" } },
            ["Int64"] = new EditorCase { Property = "Int64", Template = "Int64", Expected = new[] { "type=\"number\"", "name=\"__Invariant\" value=\"Int64\"" } },
            ["Link"] = new EditorCase { Property = "Link", Template = "Link", Expected = new[] { "data-field-id=\"Link\"", "value=\"https://example.com/a\"", "$('#Link').val(val)", ".entityPicker(" } },
            ["Liquid"] = new EditorCase { Property = "Liquid", Template = "Liquid", Expected = new[] { "$('#Liquid')", "{{ Customer.Name }}" } },
            ["Media"] = new EditorCase { Property = "Media", Template = "Media", Expected = new[] { "fu-container", "data-accept=\".jpg,.png\"", "dropzoneWrapper(" } },
            ["MediaMultiFile"] = new EditorCase
            {
                Property = "Media",
                Template = "Media",
                ViewData = new Dictionary<string, object>
                {
                    ["multifile"] = true,
                    ["entityType"] = "Product",
                    ["uploadedFiles"] = new List<IMediaFile>
                    {
                        new ProductMediaFile { Id = 11, MediaFileId = 5, DisplayOrder = 1, MediaFile = new MediaFile { Id = 5, Name = "shoe.jpg", MediaType = "image" } }
                    }
                },
                Expected = new[] { "data-entity-media-id=\"11\"", "shoe.jpg", "file-preview-template" }
            },
            ["QtyInput"] = new EditorCase { Property = "Qty", Template = "QtyInput", Expected = new[] { "qty-input", "data-max=\"10\"" } },
            ["Range"] = new EditorCase { Property = "Range", Template = "Range", Expected = new[] { "type=\"range\"", "data-target=\"#Range\"", "value=\"30\"" } },
            ["Time"] = new EditorCase { Property = "Date", Template = "Time", Expected = new[] { "id=\"Date-parent\"", "data-format=\"LT\"" } },
        };

        public IActionResult Editor(string @case)
        {
            var editorCase = EditorCases[@case];
            ViewBag.Property = editorCase.Property;
            ViewBag.Template = editorCase.Template;
            ViewBag.TemplateViewData = editorCase.ViewData;
            return View(new TemplatesTestModel());
        }

        public IActionResult Display() => View(new TemplatesTestModel());

        public IActionResult EntityPicker() => View();

        public IActionResult Pager() => View();
    }
}
