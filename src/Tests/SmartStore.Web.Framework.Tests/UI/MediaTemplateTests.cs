using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using NUnit.Framework;
using SmartStore.Core.Domain.Media;
using SmartStore.Services.Media;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Web.Framework.Tests.UI
{
    /// <summary>
    /// Renders <c>Html.MediaThumbnail</c> for each media type. The app has one stub template for each file in SmartStore.Web's
    /// Views/Shared/MediaTemplates, under the same file name (copied to UI/MediaTemplates by the project file),
    /// and serves its views through a case-sensitive file provider, so a template name that differs from the file in case fails on Windows too.
    /// </summary>
    [TestFixture]
    public class MediaTemplateTests
    {
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;
        private string _contentRoot;
        private string[] _templateNames;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            _templateNames = Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "UI", "MediaTemplates"), "*.cshtml")
                .Select(Path.GetFileNameWithoutExtension)
                .ToArray();

            _contentRoot = Path.Combine(Path.GetTempPath(), "sm-mediatemplates-" + Path.GetRandomFileName());
            var templatesDir = Directory.CreateDirectory(Path.Combine(_contentRoot, "Views", "Shared", "MediaTemplates")).FullName;
            foreach (var name in _templateNames)
            {
                File.WriteAllText(Path.Combine(templatesDir, name + ".cshtml"), "@model SmartStore.Web.Framework.Modelling.MediaTemplateModel\n" + name + " @Model.ThumbSize");
            }

            File.WriteAllText(
                Path.Combine(Directory.CreateDirectory(Path.Combine(_contentRoot, "Views", "MediaTest")).FullName, "Thumbnail.cshtml"),
                "@using SmartStore.Web.Framework\n@model SmartStore.Services.Media.MediaFileInfo\n@Html.MediaThumbnail(Model, 64, new { alt = \"a\", title = \"t\" })");

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = _contentRoot,
                // Runtime compilation takes its references from the application's dependency context.
                ApplicationName = typeof(MediaTemplateTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer();
            builder.Environment.ContentRootFileProvider = new CaseSensitiveFileProvider(_contentRoot);

#pragma warning disable ASPDEPR003 // Runtime compilation, as theme and plugin views use it (AddSmartStoreTheming).
            builder.Services.AddControllersWithViews()
                .AddApplicationPart(typeof(MediaTemplateTests).Assembly)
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

            if (_contentRoot != null && Directory.Exists(_contentRoot))
            {
                Directory.Delete(_contentRoot, true);
            }
        }

        [TestCase("image")]
        [TestCase("video")]
        [TestCase("audio")]
        [TestCase("document")]
        [TestCase("text")]
        [TestCase("bin")]
        public async Task MediaThumbnail_renders_the_template_of_each_media_type(string mediaType)
        {
            Assert.That((string)(MediaType)mediaType, Is.EqualTo(mediaType), "a media type of the app");

            // The template file, whatever its case: the case-sensitive provider makes the helper's name match it exactly.
            var template = _templateNames.SingleOrDefault(x => x.Equals(mediaType, StringComparison.OrdinalIgnoreCase));
            Assert.That(template, Is.Not.Null, $"SmartStore.Web has a template for '{mediaType}'");

            var response = await _client.GetAsync("/MediaTest/Thumbnail?type=" + mediaType);
            var body = await response.Content.ReadAsStringAsync();

            Assert.That((int)response.StatusCode, Is.EqualTo(200), body);
            Assert.That(body.Trim(), Is.EqualTo(template + " 64"));
        }

        [Test]
        public async Task Template_is_found_only_by_its_exact_name()
        {
            // Proves the provider: on Windows the physical file provider alone would find "image".
            var body = await _client.GetStringAsync("/MediaTest/Partial?name=MediaTemplates/Image");
            Assert.That(body.Trim(), Is.EqualTo("Image 64"));

            // The test server passes the view engine's exception through instead of a 500 response.
            var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _client.GetAsync("/MediaTest/Partial?name=MediaTemplates/image"));
            Assert.That(ex.Message, Does.Contain("'MediaTemplates/image' was not found"));
        }

        /// <summary>
        /// A physical file provider that finds a file only when every segment of the path matches the disk in case, as on Linux.
        /// </summary>
        private class CaseSensitiveFileProvider : IFileProvider
        {
            private readonly string _root;
            private readonly PhysicalFileProvider _inner;

            public CaseSensitiveFileProvider(string root)
            {
                _root = root;
                _inner = new PhysicalFileProvider(root);
            }

            public IFileInfo GetFileInfo(string subpath)
            {
                var dir = _root;
                foreach (var segment in subpath.Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!Directory.Exists(dir) || !Directory.EnumerateFileSystemEntries(dir).Select(Path.GetFileName).Contains(segment, StringComparer.Ordinal))
                    {
                        return new NotFoundFileInfo(subpath);
                    }

                    dir = Path.Combine(dir, segment);
                }

                return _inner.GetFileInfo(subpath);
            }

            public IDirectoryContents GetDirectoryContents(string subpath) => _inner.GetDirectoryContents(subpath);

            public IChangeToken Watch(string filter) => _inner.Watch(filter);
        }
    }

    public class MediaTestController : Controller
    {
        private static MediaFileInfo CreateFile(string type) => new MediaFileInfo(new MediaFile { Id = 1, Name = "file", MediaType = type }, null, null, string.Empty);

        public IActionResult Thumbnail(string type) => View(CreateFile(type));

        public IActionResult Partial(string name) => PartialView(name, new MediaTemplateModel(CreateFile("image"), false) { ThumbSize = 64 });
    }
}
