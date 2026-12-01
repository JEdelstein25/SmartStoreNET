using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Plugins;
using SmartStore.Core.Themes;
using SmartStore.Utilities;
using SmartStore.Web.Framework.Plugins;
using SmartStore.Web.Framework.Theming;

namespace SmartStore.Web.Framework.Tests.Plugins
{
    /// <summary>
    /// Loads Plugins/TestPlugin through <see cref="PluginManager"/> from the plugin folder of the test app in Plugins/App.
    /// The test project does not reference the plugin; its build only copies TestPlugin.dll into that folder.
    /// </summary>
    [TestFixture]
    public class PluginApplicationPartTests
    {
        private const string PluginAssemblyName = "TestPlugin";

        private string _contentRoot;
        private object[] _commonHelperState;
        private WebApplication _app;
        private System.Net.Http.HttpClient _client;

        // CommonHelper keeps the host in static fields; the other fixtures expect the unhosted state.
        private static readonly FieldInfo[] _commonHelperFields = new[] { "_hostEnvironment", "_configuration", "_isDevEnvironment" }
            .Select(x => typeof(CommonHelper).GetField(x, BindingFlags.NonPublic | BindingFlags.Static))
            .ToArray();

        [OneTimeSetUp]
        public async Task SetUp()
        {
            _contentRoot = Path.Combine(TestContext.CurrentContext.TestDirectory, "Plugins", "App");
            _commonHelperState = _commonHelperFields.Select(x => x.GetValue(null)).ToArray();

            Assert.That(AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetName().Name), Does.Not.Contain(PluginAssemblyName), "plugin not loaded before PluginManager");

            var builder = CreateBuilder();

            // As the host does: plugins load before the services are configured.
            CommonHelper.InitializeHosting(builder.Environment, builder.Configuration);
            PluginManager.Initialize();

            builder.Services.AddControllersWithViews()
                .AddSmartStoreTheming()
                .AddSmartStorePlugins();

            _app = await StartAsync(builder);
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

            for (var i = 0; i < _commonHelperFields.Length; i++)
            {
                _commonHelperFields[i].SetValue(null, _commonHelperState[i]);
            }
        }

        private WebApplicationBuilder CreateBuilder()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = _contentRoot,
                // Runtime compilation takes its references from the application's dependency context.
                ApplicationName = typeof(PluginApplicationPartTests).Assembly.GetName().Name,
                // Keeps the app updater from looking for update packages.
                EnvironmentName = "Development"
            });
            builder.WebHost.UseTestServer();

            // No themes: views come from the plugin's area folders only.
            builder.Services.AddSingleton(new Mock<IThemeRegistry>().Object);

            return builder;
        }

        private static async Task<WebApplication> StartAsync(WebApplicationBuilder builder)
        {
            var app = builder.Build();
            app.MapControllerRoute("areas", "{area:exists}/{controller}/{action}");
            await app.StartAsync();
            return app;
        }

        [Test]
        public void Plugin_assembly_is_loaded_from_the_plugin_folder()
        {
            var assembly = PluginManager.PluginAssemblies.SingleOrDefault(x => x.GetName().Name == PluginAssemblyName);

            Assert.That(assembly, Is.Not.Null);
            // PluginManager loads the shadow copy, so files in the plugin folder stay replaceable.
            Assert.That(Path.GetDirectoryName(assembly.Location), Is.Not.EqualTo(Path.Combine(_contentRoot, "Plugins", "SmartStore.TestPlugin")));
            Assert.That(File.Exists(Path.Combine(_contentRoot, "Plugins", "SmartStore.TestPlugin", PluginAssemblyName + ".dll")));
        }

        [Test]
        public async Task Plugin_action_renders_view_deployed_in_plugin_folder()
        {
            var response = await _client.GetAsync("/SmartStore.TestPlugin/Hello/Index");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
            Assert.That((await response.Content.ReadAsStringAsync()).Trim(), Is.EqualTo("Hello from the deployed view of TestPlugin"));
        }

        [Test]
        public async Task Plugin_action_renders_view_compiled_into_plugin_assembly()
        {
            var response = await _client.GetAsync("/SmartStore.TestPlugin/Hello/Compiled");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
            Assert.That((await response.Content.ReadAsStringAsync()).Trim(), Is.EqualTo("Hello from the compiled view of TestPlugin"));
        }

        [Test]
        public async Task Without_plugin_parts_the_plugin_action_is_not_found()
        {
            // Control: the plugin assembly is loaded, but MVC only finds its controller through AddSmartStorePlugins.
            var builder = CreateBuilder();
            builder.Services.AddControllersWithViews().AddSmartStoreTheming();

            await using var app = await StartAsync(builder);
            using var client = app.GetTestClient();

            var response = await client.GetAsync("/SmartStore.TestPlugin/Hello/Index");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
    }
}
