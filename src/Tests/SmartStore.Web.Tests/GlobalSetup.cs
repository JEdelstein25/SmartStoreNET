using System;
using System.IO;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Utilities;

namespace SmartStore.Web.Tests
{
    /// <summary>
    /// Maps "~/" to a temporary directory, so App_Data (Tenants/Default/Settings.txt) is the tests' own and not
    /// SmartStore.Web's in the working tree, which a developer may have filled by installing the store.
    /// </summary>
    [SetUpFixture]
    public class GlobalSetup
    {
        private string _contentRoot;

        [OneTimeSetUp]
        public void SetUp()
        {
            _contentRoot = Path.Combine(Path.GetTempPath(), "SmartStore.Web.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_contentRoot);

            CommonHelper.InitializeHosting(new HostingEnvironment
            {
                EnvironmentName = Environments.Development,
                ApplicationName = typeof(GlobalSetup).Assembly.GetName().Name,
                ContentRootPath = _contentRoot,
                ContentRootFileProvider = new PhysicalFileProvider(_contentRoot)
            }, CommonHelper.Configuration);

            DataSettings.Reload();
            Assert.That(DataSettings.Current.IsValid(), Is.False, "Settings.txt was read from outside the temporary App_Data");
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            DataSettings.Reload();
            Directory.Delete(_contentRoot, true);
        }
    }
}
