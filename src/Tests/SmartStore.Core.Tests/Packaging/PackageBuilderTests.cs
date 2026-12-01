using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.FileProviders.Physical;
using Moq;
using NUnit.Framework;
using SmartStore.Core.IO;
using SmartStore.Core.Logging;
using SmartStore.Core.Packaging;
using SmartStore.Core.Plugins;

namespace SmartStore.Core.Tests.Packaging
{
    [TestFixture]
    public class PackageBuilderTests
    {
        private string _rootPath;

        [SetUp]
        public void SetUp()
        {
            _rootPath = Path.Combine(Path.GetTempPath(), "PackageBuilderTests", Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_rootPath, true);
        }

        [Test]
        public void Skips_pdb_obj_and_exclude_files_in_any_case()
        {
            var pluginPath = Path.Combine(_rootPath, "Plugins", "MyPlugin");
            Directory.CreateDirectory(Path.Combine(pluginPath, "obj"));
            foreach (var name in new[] { "a.dll", "a.pdb", "b.PDB", "c.exclude", Path.Combine("obj", "x.cs") })
            {
                File.WriteAllText(Path.Combine(pluginPath, name), name);
            }

            var vpp = new DefaultVirtualPathProvider(NullLogger.Instance, new PhysicalFileProvider(_rootPath, ExclusionFilters.None));
            var env = new Mock<IApplicationEnvironment>();
            env.Setup(x => x.WebRootFolder).Returns(new VirtualFolder("~/", vpp));

            var descriptor = new PluginDescriptor { FolderName = "MyPlugin", FriendlyName = "My Plugin" };

            using var package = new PackageBuilder(env.Object).BuildPackage(descriptor);
            using var archive = new ZipArchive(package, ZipArchiveMode.Read);

            var contentEntries = archive.Entries
                .Select(x => x.FullName)
                .Where(x => x.StartsWith("Content/", StringComparison.Ordinal))
                .ToList();

            Assert.That(contentEntries, Is.EqualTo(new[] { "Content/Plugins/MyPlugin/a.dll" }));
            Assert.That(archive.Entries.Select(x => x.FullName), Has.Some.EndsWith(".nuspec"));
        }
    }
}
