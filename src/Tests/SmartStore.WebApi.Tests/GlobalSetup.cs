using System;
using System.IO;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using NUnit.Framework;
using SmartStore.Core.Plugins;
using SmartStore.Utilities;

namespace SmartStore.WebApi.Tests
{
    /// <summary>
    /// Maps "~/" to a temporary directory, so App_Data (Tenants/Default/InstalledPlugins.txt) is the tests' own
    /// and not SmartStore.Web's in the working tree, which a developer may have filled to run the store.
    /// </summary>
    // Maps ~/ to a temporary directory; not the database GlobalSetup that other test projects use to report skipped database tests.
    [SetUpFixture]
    public class GlobalSetup
    {
        private string _contentRoot;

        [OneTimeSetUp]
        public void SetUp()
        {
            _contentRoot = Path.Combine(Path.GetTempPath(), "SmartStore.WebApi.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_contentRoot);

            CommonHelper.InitializeHosting(new HostingEnvironment
            {
                EnvironmentName = Environments.Development,
                ApplicationName = typeof(GlobalSetup).Assembly.GetName().Name,
                ContentRootPath = _contentRoot,
                ContentRootFileProvider = new PhysicalFileProvider(_contentRoot)
            }, CommonHelper.Configuration);

            // PluginFileParser fixes the file path on first use.
            Assert.That(PluginFileParser.InstalledPluginsFilePath, Does.StartWith(_contentRoot));
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            Directory.Delete(_contentRoot, true);
        }
    }
}
