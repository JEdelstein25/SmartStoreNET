using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Themes;
using SmartStore.Web.Framework.Bundling;
using SmartStore.Web.Infrastructure;

namespace SmartStore.Web.Framework.Tests.Bundling
{
    /// <summary>
    /// Every bundle that a view of the storefront, the Admin area or a plugin references
    /// (Html.AddScriptParts("~/bundles/codemirror") and the like) is registered by SmartStore.Web's
    /// <see cref="DefaultBundles"/> (compiled into this project from SmartStore.Web), its files exist,
    /// and the bundle middleware serves it from the SmartStore.Web folder.
    /// </summary>
    [TestFixture]
    public class ViewBundleTests
    {
        // Html.Add/AppendScriptParts, Html.Add/AppendCssFileParts, and MVC 5's Scripts/Styles.Render.
        private static readonly Regex s_assetCall = new Regex(
            @"\b(?:(?:Add|Append)(?:Script|CssFile)Parts|(?:Scripts|Styles)\.Render)\s*\((?<args>[^)]*)\)",
            RegexOptions.Compiled | RegexOptions.Singleline);

        private static readonly Regex s_literal = new Regex(@"""(?<value>~/[^""]+)""", RegexOptions.Compiled);

        private string _srcRoot;
        private string _webRoot;
        private BundleCollection _bundles;
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "SmartStoreNET.slnx")))
            {
                dir = dir.Parent;
            }

            Assert.That(dir, Is.Not.Null, "src/SmartStoreNET.slnx above the test directory");
            _srcRoot = dir.FullName;
            _webRoot = Path.Combine(_srcRoot, "Presentation", "SmartStore.Web");

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = _webRoot,
                // Production: bundles are minified, as on a live shop.
                EnvironmentName = "Production"
            });
            builder.WebHost.UseTestServer();
            builder.Services.AddSmartStoreAssets();
            builder.Services.AddSingleton(new Mock<IThemeRegistry>().Object);

            _app = builder.Build();
            _bundles = _app.Services.GetRequiredService<BundleCollection>();
            new DefaultBundles().RegisterBundles(_bundles);
            _app.UseSmartStoreAssets();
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

        [Test]
        public void Views_reference_only_registered_bundles()
        {
            var references = GetBundleReferences();
            Assert.That(references, Is.Not.Empty, "the views reference bundles such as ~/bundles/codemirror");

            // Exact and case-sensitive, as Linux looks up files.
            var registered = new HashSet<string>(_bundles.All.Select(x => x.Path), StringComparer.Ordinal);
            var unregistered = references
                .Where(x => !registered.Contains(x.Bundle))
                .Select(x => $"{x.Bundle} ({x.View})")
                .ToList();

            Assert.That(unregistered, Is.Empty, "bundles that views reference but DefaultBundles does not register");
        }

        [Test]
        public void Referenced_bundles_include_only_existing_files()
        {
            var missing = GetReferencedBundles()
                .SelectMany(b => b.Files.Where(f => !FileExistsExactly(f)).Select(f => $"{f} (bundle {b.Path})"))
                .ToList();

            Assert.That(missing, Is.Empty, "files of referenced bundles that do not exist under SmartStore.Web, compared case-sensitively");
        }

        [Test]
        public async Task Referenced_bundles_are_served()
        {
            var failures = new List<string>();

            foreach (var bundle in GetReferencedBundles())
            {
                var response = await _client.GetAsync(bundle.Path.TrimStart('~'));
                var body = await response.Content.ReadAsStringAsync();

                if (response.StatusCode != HttpStatusCode.OK || body.Length == 0)
                {
                    failures.Add($"{bundle.Path}: {(int)response.StatusCode}, {body.Length} chars");
                }
            }

            Assert.That(failures, Is.Empty);
        }

        private IEnumerable<Bundle> GetReferencedBundles()
        {
            return GetBundleReferences()
                .Select(x => x.Bundle)
                .Distinct(StringComparer.Ordinal)
                .Select(x => _bundles.All.FirstOrDefault(b => b.Path == x))
                .Where(x => x != null)
                .ToList();
        }

        /// <summary>
        /// The app-relative paths without a file extension (bundles, not files) that the views of SmartStore.Web
        /// (storefront, Admin area and themes) and of the plugins pass to the page asset helpers.
        /// </summary>
        private List<(string Bundle, string View)> GetBundleReferences()
        {
            var views = new[] { _webRoot, Path.Combine(_srcRoot, "Plugins") }
                .SelectMany(x => Directory.EnumerateFiles(x, "*.cshtml", SearchOption.AllDirectories))
                .Where(x => !x.Split(Path.DirectorySeparatorChar).Any(s => s == "bin" || s == "obj"));

            var result = new List<(string, string)>();

            foreach (var view in views)
            {
                foreach (System.Text.RegularExpressions.Match call in s_assetCall.Matches(File.ReadAllText(view)))
                {
                    foreach (System.Text.RegularExpressions.Match literal in s_literal.Matches(call.Groups["args"].Value))
                    {
                        var path = literal.Groups["value"].Value;
                        if (!Path.HasExtension(path))
                        {
                            result.Add((path, Path.GetRelativePath(_srcRoot, view).Replace('\\', '/')));
                        }
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Whether the app-relative file exists with exactly this spelling, also on Windows and macOS file systems.
        /// </summary>
        private bool FileExistsExactly(string appRelativePath)
        {
            var current = _webRoot;

            foreach (var segment in appRelativePath.TrimStart('~', '/').Split('/'))
            {
                if (!Directory.Exists(current))
                {
                    return false;
                }

                var match = Directory.EnumerateFileSystemEntries(current)
                    .FirstOrDefault(x => string.Equals(Path.GetFileName(x), segment, StringComparison.Ordinal));
                if (match == null)
                {
                    return false;
                }

                current = match;
            }

            return File.Exists(current);
        }
    }
}
