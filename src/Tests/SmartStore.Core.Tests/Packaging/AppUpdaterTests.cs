using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Versioning;
using System.Text;
using NUnit.Framework;
using SmartStore.Core.Packaging;

namespace SmartStore.Core.Tests.Packaging
{
    [TestFixture]
    public class AppUpdaterTests
    {
        private string _appPath;
        private string _updatePath;

        [SetUp]
        public void SetUp()
        {
            _appPath = Path.Combine(Path.GetTempPath(), "AppUpdaterTests", Guid.NewGuid().ToString("N"));
            _updatePath = Path.Combine(_appPath, "App_Data", "Update");
            Directory.CreateDirectory(_updatePath);
            Directory.CreateDirectory(Path.Combine(_appPath, "Views"));
            File.WriteAllText(Path.Combine(_appPath, "Views", "Index.cshtml"), "current");
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_appPath, true);
        }

        [Test]
        public void Refuses_a_NET_Framework_package_and_moves_it_aside()
        {
            var packagePath = WritePackage(".NETFramework,Version=v4.7.2");

            bool updated;
            using (var updater = new AppUpdater(_appPath))
            {
                updated = updater.TryUpdateFromPackage();
            }

            Assert.That(updated, Is.False);
            Assert.That(File.ReadAllText(Path.Combine(_appPath, "Views", "Index.cshtml")), Is.EqualTo("current"));
            Assert.That(File.Exists(Path.Combine(_appPath, "bin", "SmartStore.Core.dll")), Is.False);
            Assert.That(Directory.Exists(Path.Combine(_appPath, "App_Data", "_Backup")), Is.False);
            Assert.That(File.Exists(packagePath), Is.False);
            Assert.That(File.Exists(packagePath + ".incompatible"), Is.True);
            Assert.That(File.ReadAllText(Path.Combine(_updatePath, "Updater.99.0.0.log")), Does.Contain(".NETFramework,Version=v4.7.2"));

            // The next start does not find the package again.
            using (var updater = new AppUpdater(_appPath))
            {
                Assert.That(updater.TryUpdateFromPackage(), Is.False);
            }
            Assert.That(File.Exists(packagePath + ".incompatible"), Is.True);
        }

        [Test]
        public void Applies_a_NET_10_package()
        {
            var packagePath = WritePackage(".NETCoreApp,Version=v10.0");

            bool updated;
            using (var updater = new AppUpdater(_appPath))
            {
                updated = updater.TryUpdateFromPackage();
            }

            Assert.That(updated, Is.True);
            Assert.That(File.ReadAllText(Path.Combine(_appPath, "Views", "Index.cshtml")), Is.EqualTo("updated"));
            Assert.That(File.Exists(Path.Combine(_appPath, "bin", "SmartStore.Core.dll")), Is.True);
            Assert.That(File.Exists(packagePath + ".applied"), Is.True);
            Assert.That(File.Exists(packagePath + ".incompatible"), Is.False);
        }

        [Test]
        public void Refuses_a_package_without_SmartStore_Core()
        {
            var packagePath = WritePackage(null);

            using (var updater = new AppUpdater(_appPath))
            {
                Assert.That(updater.TryUpdateFromPackage(), Is.False);
            }

            Assert.That(File.ReadAllText(Path.Combine(_appPath, "Views", "Index.cshtml")), Is.EqualTo("current"));
            Assert.That(File.Exists(packagePath + ".incompatible"), Is.True);
        }

        /// <summary>
        /// Writes an update package with a view and, unless <paramref name="targetFramework"/> is <c>null</c>,
        /// a SmartStore.Core.dll that targets it.
        /// </summary>
        private string WritePackage(string targetFramework)
        {
            var files = new List<KeyValuePair<string, Func<Stream>>>
            {
                new KeyValuePair<string, Func<Stream>>("Content/Views/Index.cshtml", () => new MemoryStream(Encoding.UTF8.GetBytes("updated")))
            };

            if (targetFramework != null)
            {
                var assembly = CreateAssembly(targetFramework);
                files.Add(new KeyValuePair<string, Func<Stream>>("Content/bin/SmartStore.Core.dll", () => new MemoryStream(assembly)));
            }

            var manifest = new PackageManifest { Id = "SmartStore", Version = "99.0.0", Description = "Update" };
            manifest.Authors.Add("SmartStore AG");

            var path = Path.Combine(_updatePath, "SmartStore.99.0.0.nupkg");
            using (var stream = File.Create(path))
            {
                PackageArchive.Write(stream, manifest, files);
            }

            return path;
        }

        private static byte[] CreateAssembly(string targetFramework)
        {
            var builder = new PersistedAssemblyBuilder(new AssemblyName("SmartStore.Core"), typeof(object).Assembly);
            builder.SetCustomAttribute(new CustomAttributeBuilder(typeof(TargetFrameworkAttribute).GetConstructor(new[] { typeof(string) }), new object[] { targetFramework }));
            builder.DefineDynamicModule("SmartStore.Core");

            using (var stream = new MemoryStream())
            {
                builder.Save(stream);
                return stream.ToArray();
            }
        }
    }
}
