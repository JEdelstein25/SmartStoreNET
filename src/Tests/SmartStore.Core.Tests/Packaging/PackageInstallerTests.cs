using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.FileProviders.Physical;
using Moq;
using NUnit.Framework;
using SmartStore.Core.IO;
using SmartStore.Core.Logging;
using SmartStore.Core.Packaging;
using SmartStore.Core.Plugins;
using SmartStore.Core.Themes;

namespace SmartStore.Core.Tests.Packaging
{
    /// <summary>
    /// Packages must keep installing across the move off NuGet.Core 2.x: those that SmartStore 4.x built with NuGet.Core,
    /// and those the new PackageBuilder writes.
    /// </summary>
    [TestFixture]
    public class PackageInstallerTests
    {
        private string _rootPath;
        private string _appPath;

        [SetUp]
        public void SetUp()
        {
            _rootPath = Path.Combine(Path.GetTempPath(), "PackageInstallerTests", Guid.NewGuid().ToString("N"));
            _appPath = Path.Combine(_rootPath, "app");
            Directory.CreateDirectory(_appPath);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_rootPath, true);
        }

        // Built with NuGet.Core 2.14's PackageBuilder the way SmartStore 4.x's PackageBuilder called it.
        // The -mono package has the escaped-backslash entry names NuGet.Core wrote when it ran outside Windows.
        [TestCase("SmartStore.Plugin.Legacy.Sample.4.1.0.nupkg")]
        [TestCase("SmartStore.Plugin.Legacy.Sample.4.1.0-mono.nupkg")]
        public void Installs_a_plugin_package_built_by_NuGet_Core_2(string fileName)
        {
            var info = Install(Path.Combine(TestContext.CurrentContext.TestDirectory, "Files", "Packaging", fileName));

            Assert.That(info.Id, Is.EqualTo("SmartStore.Plugin.Legacy.Sample"));
            Assert.That(info.Version, Is.EqualTo("4.1.0"));
            Assert.That(info.Name, Is.EqualTo("Legacy Sample"));
            Assert.That(info.Type, Is.EqualTo("Plugin"));
            Assert.That(info.SkippedFiles, Is.Empty);
            Assert.That(info.ExtensionDescriptor.Name, Is.EqualTo("Legacy Sample"));
            Assert.That(info.ExtensionDescriptor.Version, Is.EqualTo(new Version(4, 1, 0)));

            Assert.That(InstalledFiles(), Is.EqualTo(new[]
            {
                "Plugins/Legacy.Sample/Description.txt",
                "Plugins/Legacy.Sample/LICENSE",
                "Plugins/Legacy.Sample/Legacy.Sample.dll",
                "Plugins/Legacy.Sample/Views/Sub Dir/Index Ä(1)+.cshtml"
            }));
            Assert.That(File.ReadAllText(Path.Combine(_appPath, "Plugins", "Legacy.Sample", "Legacy.Sample.dll")), Is.EqualTo("MZ legacy assembly bytes\n"));
            Assert.That(File.ReadAllText(Path.Combine(_appPath, "Plugins", "Legacy.Sample", "Views", "Sub Dir", "Index Ä(1)+.cshtml")), Is.EqualTo("@* legacy view *@\n<p>Hello</p>\n"));
        }

        [Test]
        public void Installs_a_theme_package_built_by_NuGet_Core_2()
        {
            var info = Install(Path.Combine(TestContext.CurrentContext.TestDirectory, "Files", "Packaging", "SmartStore.Theme.LegacyTheme.1.0.nupkg"));

            Assert.That(info.Id, Is.EqualTo("SmartStore.Theme.LegacyTheme"));
            Assert.That(info.Version, Is.EqualTo("1.0"));
            Assert.That(info.Type, Is.EqualTo("Theme"));
            Assert.That(info.ExtensionDescriptor.Name, Is.EqualTo("Legacy Theme"));

            Assert.That(InstalledFiles(), Is.EqualTo(new[]
            {
                "Themes/LegacyTheme/Content/theme.scss",
                "Themes/LegacyTheme/theme.config"
            }));
            Assert.That(File.ReadAllText(Path.Combine(_appPath, "Themes", "LegacyTheme", "Content", "theme.scss")), Is.EqualTo(".legacy { color: red; }\n"));
        }

        [Test]
        public void Installs_what_PackageBuilder_builds_for_a_plugin_and_a_theme()
        {
            var webRoot = Path.Combine(_rootPath, "web");
            var pluginPath = Path.Combine(webRoot, "Plugins", "My.Plugin");
            var themePath = Path.Combine(webRoot, "Themes", "MyTheme");
            var files = new[]
            {
                "Plugins/My.Plugin/Description.txt",
                "Plugins/My.Plugin/My.Plugin.dll",
                "Plugins/My.Plugin/Views/Sub Dir/Index Ä(1)+#.cshtml",
                "Themes/MyTheme/Content/theme.scss",
                "Themes/MyTheme/theme.config"
            };
            foreach (var file in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(webRoot, file)));
                File.WriteAllText(Path.Combine(webRoot, file), "content of " + file);
            }
            File.WriteAllText(Path.Combine(pluginPath, "Description.txt"),
                "FriendlyName: My Plugin\nSystemName: My.Plugin\nVersion: 1.2.3\nMinAppVersion: 4.2.0\nFileName: My.Plugin.dll\n");
            File.WriteAllText(Path.Combine(themePath, "theme.config"),
                "<?xml version=\"1.0\" encoding=\"utf-8\" ?>\n<Theme title=\"My Theme\" author=\"Me\" version=\"2.0\" />\n");

            var vpp = new DefaultVirtualPathProvider(NullLogger.Instance, new PhysicalFileProvider(webRoot, ExclusionFilters.None));
            var env = new Mock<IApplicationEnvironment>();
            env.Setup(x => x.WebRootFolder).Returns(new VirtualFolder("~/", vpp));
            var builder = new PackageBuilder(env.Object);

            var pluginDescriptor = PluginFileParser.ParsePluginDescriptionFile(Path.Combine(pluginPath, "Description.txt"));
            pluginDescriptor.FolderName = "My.Plugin";
            PackageInfo pluginInfo;
            using (var package = builder.BuildPackage(pluginDescriptor))
            {
                pluginInfo = Install(package);
            }

            PackageInfo themeInfo;
            using (var package = builder.BuildPackage(ThemeManifest.Create(themePath)))
            {
                themeInfo = Install(package);
            }

            Assert.That(pluginInfo.Id, Is.EqualTo("SmartStore.Plugin.My.Plugin"));
            Assert.That(pluginInfo.Version, Is.EqualTo("1.2.3"));
            Assert.That(pluginInfo.Type, Is.EqualTo("Plugin"));
            Assert.That(pluginInfo.ExtensionDescriptor.Name, Is.EqualTo("My Plugin"));
            Assert.That(themeInfo.Id, Is.EqualTo("SmartStore.Theme.MyTheme"));
            Assert.That(themeInfo.Version, Is.EqualTo("2.0"));
            Assert.That(themeInfo.Type, Is.EqualTo("Theme"));
            Assert.That(themeInfo.ExtensionDescriptor.Name, Is.EqualTo("My Theme"));

            Assert.That(InstalledFiles(), Is.EqualTo(files));
            foreach (var file in files)
            {
                Assert.That(File.ReadAllBytes(Path.Combine(_appPath, file)), Is.EqualTo(File.ReadAllBytes(Path.Combine(webRoot, file))), file);
            }
        }

        private PackageInfo Install(string packagePath)
        {
            using var stream = File.OpenRead(packagePath);
            return Install(stream);
        }

        private PackageInfo Install(Stream package)
        {
            var vpp = new Mock<IVirtualPathProvider>();
            vpp.Setup(x => x.Combine(It.IsAny<string[]>())).Returns((string[] paths) => string.Join("/", paths));
            vpp.Setup(x => x.MapPath(It.IsAny<string>())).Returns((string path) => Path.Combine(_appPath, path.TrimStart('~', '/', '\\')));

            var installer = new PackageInstaller(
                vpp.Object,
                Mock.Of<IPluginFinder>(),
                Mock.Of<IThemeRegistry>(),
                Mock.Of<IFolderUpdater>(),
                Mock.Of<INotifier>(),
                NullLogger.Instance);

            return installer.Install(package, "~/", _appPath);
        }

        private string[] InstalledFiles()
        {
            return Directory.GetFiles(_appPath, "*", SearchOption.AllDirectories)
                .Select(x => Path.GetRelativePath(_appPath, x).Replace('\\', '/'))
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();
        }
    }
}
