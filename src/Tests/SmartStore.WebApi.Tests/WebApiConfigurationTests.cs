using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Services.Configuration;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Localization;
using SmartStore.Core.Plugins;
using SmartStore.Core.Security;
using SmartStore.Services;
using SmartStore.Services.Helpers;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.Theming;
using SmartStore.Web.Framework.UI;
using SmartStore.Web.Framework.WebApi;
using SmartStore.Web.Framework.WebApi.Caching;
using SmartStore.WebApi.Controllers;
using SmartStore.WebApi.Security;
using SmartStore.WebApi.Services;

namespace SmartStore.WebApi.Tests
{
    /// <summary>
    /// The admin configuration page (WebApiController and Views/WebApi/Configure.cshtml, compiled at runtime from the plugin's view folder)
    /// on a test host, with the plugin service mocked.
    /// </summary>
    [TestFixture]
    public class WebApiConfigurationTests
    {
        private WebApplication _app;
        private HttpClient _client;
        private IEngine _previousEngine;
        private Mock<IWebApiPluginService> _pluginService;
        private Mock<ISettingService> _settingService;
        private HashSet<string> _granted;
        private WebApiSettings _settings;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            Localizer localizer = (key, args) => new LocalizedString(key);
            var localization = new Mock<ILocalizationService>();
            localization
                .Setup(x => x.GetResource(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((string key, int _, bool _, string _, bool _) => key);

            // MiscExtensions.GridApiInfo resolves the localization service from the engine.
            _previousEngine = Singleton<IEngine>.Instance;
            var engine = new Mock<IEngine>();
            engine.Setup(x => x.Resolve<ILocalizationService>(It.IsAny<string>())).Returns(localization.Object);
            EngineContext.Replace(engine.Object);

            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.CurrentCustomer).Returns(new Customer { Id = 1 });
            workContext.SetupGet(x => x.WorkingLanguage).Returns(new Language { Id = 1, LanguageCulture = "en-US" });

            _granted = new HashSet<string>();
            var permissions = new Mock<IPermissionService>();
            permissions.Setup(x => x.Authorize(It.IsAny<string>())).Returns((string name) => _granted.Contains(name));
            permissions.Setup(x => x.Authorize(It.IsAny<string>(), It.IsAny<Customer>())).Returns((string name, Customer _) => _granted.Contains(name));
            permissions.Setup(x => x.GetUnauthorizedMessage(It.IsAny<string>())).Returns("denied");

            _settingService = new Mock<ISettingService>();
            var commonServices = new Mock<ICommonServices>();
            commonServices.SetupGet(x => x.WorkContext).Returns(workContext.Object);
            commonServices.SetupGet(x => x.Settings).Returns(_settingService.Object);
            commonServices.SetupGet(x => x.Localization).Returns(localization.Object);

            _pluginService = new Mock<IWebApiPluginService>();
            _settings = new WebApiSettings();

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = TestContext.CurrentContext.TestDirectory,
                // Runtime compilation takes its references from the application's dependency context.
                ApplicationName = typeof(WebApiConfigurationTests).Assembly.GetName().Name
            });
            builder.WebHost.UseTestServer();

            var services = builder.Services;
            // SmartResourceDisplayName reads the request through HttpContextAccessor, which the factory sets only when it is registered.
            services.AddHttpContextAccessor();
            services.AddMemoryCache();
            services.AddSingleton<WebApiCachingControllingData>();
            services.AddSingleton<WebApiCachingUserData>();
            services.AddSingleton(localizer);
            services.AddSingleton(localization.Object);
            services.AddSingleton(workContext.Object);
            services.AddSingleton(permissions.Object);
            services.AddSingleton(commonServices.Object);
            services.AddSingleton(Mock.Of<IDateTimeHelper>());
            services.AddSingleton(Mock.Of<ILocalizationFileResolver>());
            services.AddScoped(sp => Mock.Of<SmartStore.Core.Themes.IThemeContext>());
            services.AddScoped(sp => new WebViewPageHelper { T = localizer, Services = commonServices.Object });
            services.AddTransient<ComponentRenderer<Grid>, GridRenderer>();
            services.AddTransient<ComponentRenderer<TabStrip>, TabStripRenderer>();

            // As the store's container does (WebModule): the controller comes from the container with Services set.
            services.AddSingleton<IControllerActivator, ServiceBasedControllerActivator>();
            services.AddTransient(sp => new WebApiController(
                _settings,
                _pluginService.Object,
                new AdminAreaSettings { GridPageSize = 25 },
                sp.GetRequiredService<WebApiCachingControllingData>(),
                sp.GetRequiredService<WebApiCachingUserData>())
            {
                Services = commonServices.Object,
                T = localizer
            });

#pragma warning disable ASPDEPR003 // Runtime compilation, as plugin views use it (decision #211).
            services.AddControllersWithViews()
                .AddApplicationPart(typeof(WebApiController).Assembly)
                .AddRazorRuntimeCompilation()
                // Without a database SmartController's Json.NET filter stands aside; keep the member names as it does.
                .AddJsonOptions(o => o.JsonSerializerOptions.PropertyNamingPolicy = null);
#pragma warning restore ASPDEPR003
            // The store finds area views under ~/Plugins/{area}/ (ThemeViewLocationExpander).
            services.Configure<RazorViewEngineOptions>(o => o.AreaViewLocationFormats.Insert(0, "/Plugins/{2}/Views/{1}/{0}.cshtml"));

            _app = builder.Build();
            new RouteProvider().RegisterRoutes(_app);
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
            EngineContext.Replace(_previousEngine);
        }

        [SetUp]
        public void Reset()
        {
            _granted.Clear();
            _granted.Add(Permissions.System.AccessBackend);
            _granted.Add(WebApiPermissions.Read);
            _granted.Add(WebApiPermissions.Create);
            _granted.Add(WebApiPermissions.Update);
            _granted.Add(WebApiPermissions.Delete);
            _pluginService.Reset();
            _settingService.Reset();

            var cache = _app.Services.GetRequiredService<IMemoryCache>();
            cache.Set(WebApiCachingControllingData.Key, new WebApiControllingCacheData { ValidMinutePeriod = 15 });
            cache.Set(WebApiCachingUserData.Key, new List<WebApiUserCacheData>
            {
                new WebApiUserCacheData { GenericAttributeId = 1, CustomerId = 7, Enabled = false, PublicKey = "pub7", SecretKey = "sec7" }
            });
        }

        private async Task<(string Html, string Token, string Cookie)> GetConfigurePage()
        {
            var response = await _client.GetAsync("/Plugins/SmartStore.WebApi/Configure");
            var html = await response.Content.ReadAsStringAsync();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), html);

            var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
            var cookie = response.Headers.GetValues("Set-Cookie").First(x => x.StartsWith(".AspNetCore.Antiforgery")).Split(';')[0];

            return (html, token, cookie);
        }

        private async Task<HttpResponseMessage> Post(string path, string cookie, IDictionary<string, string> form)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(form) };
            request.Headers.Add("Cookie", cookie);
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            return await _client.SendAsync(request);
        }

        [Test]
        public async Task Configure_page_renders_the_user_grid_and_the_settings()
        {
            _settings.ValidMinutePeriod = 17;

            var (html, token, _) = await GetConfigurePage();

            Assert.Multiple(() =>
            {
                Assert.That(token, Is.Not.Empty);
                Assert.That(html, Does.Not.Contain("data('tGrid')"));
                // The grid loads its rows from GridUserData of the plugin's area.
                Assert.That(html, Does.Contain("id=\"apiuser-grid\""));
                Assert.That(html, Does.Contain("/Plugins/SmartStore.WebApi/GridUserData"));
                // The API access column template with its key fields and buttons.
                Assert.That(html, Does.Contain("ApiButtonCreateKeys").And.Contain("ApiButtonDisable").And.Contain("PublicKey"));
                Assert.That(html, Does.Contain("data-url=\"/Plugins/SmartStore.WebApi\""));
                Assert.That(html, Does.Contain("http://localhost/odata/v1/$metadata"));
                Assert.That(html, Does.Match("name=\"ValidMinutePeriod\"[^>]*value=\"17\"|value=\"17\"[^>]*name=\"ValidMinutePeriod\""));
                Assert.That(html, Does.Contain("data('smartGrid')"));
                // The client templates encode every value (<#: #>): customer emails and comments must not inject markup.
                var templates = WebUtility.HtmlDecode(html);
                Assert.That(templates, Does.Not.Contain("<#="));
                Assert.That(templates, Does.Contain("<#: Email #>").And.Contain("<#: AdminComment #>").And.Contain("data-id='<#: Id #>'"));
            });
        }

        [Test]
        public async Task Configure_page_requires_the_read_permission()
        {
            _granted.Remove(WebApiPermissions.Read);

            var response = await _client.GetAsync("/Plugins/SmartStore.WebApi/Configure");

            Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task GridUserData_returns_the_users_with_their_cached_keys()
        {
            _pluginService.Setup(x => x.GetCustomers()).Returns(new List<Customer>
            {
                new Customer { Id = 7, Username = "seven", Email = "seven@example.com" },
                new Customer { Id = 8, Username = "eight", Email = "eight@example.com" },
                new Customer { Id = 9, Username = "nine", Email = "nine@example.com" }
            }.AsQueryable());

            var response = await _client.PostAsync("/Plugins/SmartStore.WebApi/GridUserData", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["page"] = "1",
                ["size"] = "2"
            }));
            var json = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), json);
            var data = Newtonsoft.Json.Linq.JObject.Parse(json);
            var rows = data["data"];

            Assert.Multiple(() =>
            {
                Assert.That((int)data["total"], Is.EqualTo(3));
                Assert.That(rows.Select(x => (int)x["Id"]), Is.EqualTo(new[] { 7, 8 }));
                Assert.That((string)rows[0]["PublicKey"], Is.EqualTo("pub7"));
                Assert.That((string)rows[0]["SecretKey"], Is.EqualTo("sec7"));
                Assert.That((bool)rows[0]["Enabled"], Is.False);
                Assert.That((string)rows[0]["ButtonDisplayEnable"], Is.EqualTo("inline-block"));
                Assert.That((string)rows[0]["LastRequestDateFriendly"], Is.EqualTo("-"));
                Assert.That((string)rows[1]["PublicKey"], Is.Null);
                Assert.That((string)rows[1]["ButtonDisplayCreateKeys"], Is.EqualTo("inline-block"));
            });
        }

        [TestCase("ApiButtonCreateKeys")]
        [TestCase("ApiButtonRemoveKeys")]
        [TestCase("ApiButtonEnable")]
        [TestCase("ApiButtonDisable")]
        public async Task Key_buttons_call_the_plugin_service(string action)
        {
            var (_, token, cookie) = await GetConfigurePage();

            var response = await Post($"/Plugins/SmartStore.WebApi/{action}?customerId=7", cookie, new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            });

            Assert.That((int)response.StatusCode, Is.LessThan(300), await response.Content.ReadAsStringAsync());
            switch (action)
            {
                case "ApiButtonCreateKeys": _pluginService.Verify(x => x.CreateKeys(7), Times.Once); break;
                case "ApiButtonRemoveKeys": _pluginService.Verify(x => x.RemoveKeys(7), Times.Once); break;
                case "ApiButtonEnable": _pluginService.Verify(x => x.EnableOrDisableUser(7, true), Times.Once); break;
                case "ApiButtonDisable": _pluginService.Verify(x => x.EnableOrDisableUser(7, false), Times.Once); break;
            }
        }

        [Test]
        public async Task Key_buttons_need_the_antiforgery_token_and_the_permission()
        {
            var (_, token, cookie) = await GetConfigurePage();

            var withoutToken = await Post("/Plugins/SmartStore.WebApi/ApiButtonCreateKeys?customerId=7", cookie, new Dictionary<string, string>());

            _granted.Remove(WebApiPermissions.Create);
            var withoutPermission = await Post("/Plugins/SmartStore.WebApi/ApiButtonCreateKeys?customerId=7", cookie, new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            });

            Assert.That(withoutToken.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            // PermissionAttribute answers a denied AJAX request with an error object, as before.
            Assert.That(await withoutPermission.Content.ReadAsStringAsync(), Does.Contain("\"error\":true"));
            _pluginService.Verify(x => x.CreateKeys(It.IsAny<int>()), Times.Never);
        }

        [Test]
        public async Task Saving_settings_stores_them_and_drops_the_cached_controlling_data()
        {
            var (_, token, cookie) = await GetConfigurePage();

            var response = await Post("/Plugins/SmartStore.WebApi/Configure", cookie, new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["savegeneralsettings"] = "savegeneralsettings",
                ["ValidMinutePeriod"] = "33",
                ["NoRequestTimestampValidation"] = "true",
                ["AllowEmptyMd5Hash"] = "false",
                ["MaxTop"] = "250",
                ["MaxExpansionDepth"] = "4",
                ["LogUnauthorized"] = "true"
            });

            var cache = _app.Services.GetRequiredService<IMemoryCache>();

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                _settingService.Verify(x => x.SaveSetting(It.Is<WebApiSettings>(s =>
                    s.ValidMinutePeriod == 33 && s.NoRequestTimestampValidation && s.MaxTop == 250 && s.MaxExpansionDepth == 4 && s.LogUnauthorized), 0), Times.Once);
                Assert.That(cache.TryGetValue(WebApiCachingControllingData.Key, out _), Is.False);
            });
        }

        [Test]
        public void Install_and_uninstall_save_and_delete_the_settings_and_drop_the_cached_data()
        {
            var cache = _app.Services.GetRequiredService<IMemoryCache>();
            var settingService = new Mock<ISettingService>();
            var localization = new Mock<ILocalizationService>();
            var descriptor = new PluginDescriptor { SystemName = WebApiGlobal.PluginSystemName };

            var plugin = new WebApiPlugin(
                Mock.Of<IPermissionService>(),
                localization.Object,
                settingService.Object,
                _app.Services.GetRequiredService<WebApiCachingControllingData>(),
                _app.Services.GetRequiredService<WebApiCachingUserData>())
            {
                PluginDescriptor = descriptor
            };

            plugin.Install();

            settingService.Verify(x => x.SaveSetting(It.IsAny<WebApiSettings>(), 0), Times.Once);
            localization.Verify(x => x.ImportPluginResourcesFromXml(descriptor, null, true, null), Times.Once);
            Assert.That(cache.TryGetValue(WebApiCachingControllingData.Key, out _), Is.False, "controlling data after install");
            Assert.That(cache.TryGetValue(WebApiCachingUserData.Key, out _), Is.False, "user data after install");
            Assert.That(PluginFileParser.ParseInstalledPluginsFile(), Does.Contain(WebApiGlobal.PluginSystemName));

            cache.Set(WebApiCachingControllingData.Key, new WebApiControllingCacheData());
            plugin.Uninstall();

            settingService.Verify(x => x.DeleteSetting<WebApiSettings>(), Times.Once);
            Assert.That(cache.TryGetValue(WebApiCachingControllingData.Key, out _), Is.False, "controlling data after uninstall");
            Assert.That(PluginFileParser.ParseInstalledPluginsFile(), Does.Not.Contain(WebApiGlobal.PluginSystemName));
        }
    }
}
