using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.FacebookAuth.Controllers;
using SmartStore.Services;
using SmartStore.Services.Authentication.External;
using SmartStore.Services.Configuration;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework;

namespace SmartStore.FacebookAuth.Tests
{
    /// <summary>
    /// Runs the plugin's Facebook sign-in on a test host whose stores have different Facebook apps.
    /// The store comes from the request host (storeN.test), Facebook's token and Graph endpoints are a fake HTTP handler.
    /// </summary>
    [TestFixture]
    public class FacebookLoginTests
    {
        private const string CallbackPath = "/Plugins/SmartStore.FacebookAuth/logincallback/";

        private readonly Dictionary<int, FacebookExternalAuthSettings> _storeSettings = new Dictionary<int, FacebookExternalAuthSettings>
        {
            [1] = new FacebookExternalAuthSettings { ClientKeyIdentifier = "app-store-1", ClientSecret = "secret-store-1" },
            [2] = new FacebookExternalAuthSettings { ClientKeyIdentifier = "app-store-2", ClientSecret = "secret-store-2" },
            [3] = new FacebookExternalAuthSettings(),
            [4] = new FacebookExternalAuthSettings { ClientKeyIdentifier = "app-store-4-old", ClientSecret = "secret-store-4-old" }
        };

        private readonly FakeFacebook _facebook = new FakeFacebook();
        private readonly List<OpenAuthenticationParameters> _authorized = new List<OpenAuthenticationParameters>();
        private WebApplication _app;
        private TestServer _server;

        [OneTimeSetUp]
        public async Task StartHost()
        {
            // The plugin reads store settings only for an installed shop.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";

            var settingService = new Mock<ISettingService>();
            foreach (var storeId in _storeSettings.Keys)
            {
                settingService.Setup(x => x.LoadSetting<FacebookExternalAuthSettings>(storeId)).Returns(() => _storeSettings[storeId]);
            }

            var authMethod = new Provider<IExternalAuthenticationMethod>(new Lazy<IExternalAuthenticationMethod, ProviderMetadata>(
                () => null,
                new ProviderMetadata { SystemName = FacebookExternalAuthMethod.SystemName }));
            var openAuthService = new Mock<IOpenAuthenticationService>();
            openAuthService.Setup(x => x.LoadExternalAuthenticationMethodBySystemName(FacebookExternalAuthMethod.SystemName, It.IsAny<int>())).Returns(authMethod);

            var authorizer = new Mock<IExternalAuthorizer>();
            authorizer.Setup(x => x.Authorize(It.IsAny<OpenAuthenticationParameters>()))
                .Callback<OpenAuthenticationParameters>(_authorized.Add)
                .Returns(new AuthorizationResult(OpenAuthenticationStatus.Authenticated));

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
            builder.WebHost.UseTestServer();
            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory(container =>
            {
                // The plugin's registrar adds the Facebook scheme to a host that already has authentication, as in SmartStore.Web.
                new DependencyRegistrar().Register(container, null, true);

                container.RegisterType<ExternalAuthFacebookController>().OnActivated(e =>
                {
                    var services = new Mock<ICommonServices>();
                    services.Setup(x => x.StoreContext).Returns(e.Context.Resolve<IStoreContext>());
                    services.Setup(x => x.Settings).Returns(settingService.Object);
                    services.Setup(x => x.Notifier).Returns(Mock.Of<INotifier>());
                    services.Setup(x => x.Localization).Returns(Mock.Of<ILocalizationService>());
                    e.Instance.Services = services.Object;
                });
            }));

            var s = builder.Services;
            s.AddHttpContextAccessor();
            s.AddAuthentication("SmartStore.Customer").AddCookie("SmartStore.Customer");
            s.AddControllersWithViews()
                .AddApplicationPart(typeof(ExternalAuthFacebookController).Assembly)
                .AddApplicationPart(typeof(FacebookLoginTests).Assembly)
                .AddControllersAsServices();
            s.AddScoped<IStoreContext, HostStoreContext>();
            s.AddSingleton(settingService.Object);
            s.AddSingleton(openAuthService.Object);
            s.AddSingleton(authorizer.Object);
            s.AddSingleton(new ExternalAuthenticationSettings
            {
                AutoRegisterEnabled = true,
                ActiveAuthenticationMethodSystemNames = new List<string> { FacebookExternalAuthMethod.SystemName }
            });
            // Configure, not PostConfigure: the OAuth post-configure step builds the backchannel from this handler.
            s.Configure<Microsoft.AspNetCore.Authentication.Facebook.FacebookOptions>(Core.FacebookAuthentication.Scheme, o => o.BackchannelHttpHandler = _facebook);

            _app = builder.Build();
            _app.UseRouting();
            _app.UseAuthentication();
            new RouteProvider().RegisterRoutes(_app);
            _app.MapControllerRoute("default", "{controller}/{action}");

            await _app.StartAsync();
            _server = _app.GetTestServer();
        }

        [OneTimeTearDown]
        public async Task StopHost()
        {
            if (_app != null)
            {
                await _app.DisposeAsync();
            }

            DataSettings.Reload();
        }

        private async Task<HttpResponseMessage> GetAsync(string url, IEnumerable<string> cookies = null)
        {
            using var client = new HttpClient(_server.CreateHandler());
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (cookies != null && cookies.Any())
            {
                request.Headers.Add("Cookie", string.Join("; ", cookies));
            }

            return await client.SendAsync(request);
        }

        private static IEnumerable<string> GetCookies(HttpResponseMessage response)
        {
            var headers = response.Headers.TryGetValues("Set-Cookie", out var values) ? values.ToList() : new List<string>();
            return SetCookieHeaderValue.ParseList(headers).Select(x => $"{x.Name}={x.Value}");
        }

        [TestCase(1, "app-store-1")]
        [TestCase(2, "app-store-2")]
        public async Task Login_redirects_to_facebook_with_the_store_app_id_and_the_unchanged_redirect_uri(int storeId, string appId)
        {
            var response = await GetAsync($"https://store{storeId}.test/Plugins/SmartStore.FacebookAuth/login?returnUrl=%2Fcart");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            var location = response.Headers.Location;
            Assert.That(location.Host, Is.EqualTo("www.facebook.com"));
            Assert.That(location.AbsolutePath, Does.EndWith("/dialog/oauth"));

            var query = QueryHelpers.ParseQuery(location.Query);
            Assert.That(query["client_id"].ToString(), Is.EqualTo(appId));
            Assert.That(query["redirect_uri"].ToString(), Is.EqualTo($"https://store{storeId}.test{CallbackPath}"));
            Assert.That(query["scope"].ToString().Split(' ', ','), Does.Contain("email"));
            Assert.That(query["response_type"].ToString(), Is.EqualTo("code"));
        }

        [Test]
        public async Task Callback_signs_in_with_the_store_app_and_passes_the_facebook_identity_to_the_authorizer()
        {
            _authorized.Clear();

            var login = await GetAsync("https://store2.test/Plugins/SmartStore.FacebookAuth/login?returnUrl=%2Fcart");
            var state = QueryHelpers.ParseQuery(login.Headers.Location.Query)["state"].ToString();

            // Facebook returns to the callback path; the Facebook handler (not an action) answers it.
            var callback = await GetAsync($"https://store2.test{CallbackPath}?code=the-code&state={Uri.EscapeDataString(state)}", GetCookies(login));
            Assert.That(callback.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), await callback.Content.ReadAsStringAsync());
            Assert.That(callback.Headers.Location.OriginalString, Does.StartWith("/Plugins/SmartStore.FacebookAuth/LoginComplete"));

            var tokenRequest = _facebook.Requests.Single(x => x.Path.EndsWith("/oauth/access_token"));
            Assert.That(tokenRequest.Form["client_id"], Is.EqualTo("app-store-2"));
            Assert.That(tokenRequest.Form["client_secret"], Is.EqualTo("secret-store-2"));
            Assert.That(tokenRequest.Form["redirect_uri"], Is.EqualTo($"https://store2.test{CallbackPath}"));
            Assert.That(tokenRequest.Form["code"], Is.EqualTo("the-code"));

            var complete = await GetAsync("https://store2.test" + callback.Headers.Location.OriginalString, GetCookies(callback));
            Assert.That(complete.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(complete.Headers.Location.OriginalString, Is.EqualTo("/cart"));

            var parameters = _authorized.Single();
            Assert.That(parameters.ProviderSystemName, Is.EqualTo(FacebookExternalAuthMethod.SystemName));
            Assert.That(parameters.ExternalIdentifier, Is.EqualTo("fb-1234"));
            Assert.That(parameters.OAuthToken, Is.EqualTo("token-for-app-store-2"));

            var claims = parameters.UserClaims.Single();
            Assert.That(claims.Contact.Email, Is.EqualTo("jane@example.com"));
            Assert.That(claims.Name.First, Is.EqualTo("Jane"));
            Assert.That(claims.Name.Last, Is.EqualTo("Doe"));

            // The external cookie is removed once the identity is handed over.
            var again = await GetAsync("https://store2.test/Plugins/SmartStore.FacebookAuth/LoginComplete?returnUrl=%2Fcart", GetCookies(callback).Where(x => !x.StartsWith("SMARTSTORE.FBAUTH")));
            Assert.That(again.Headers.Location.OriginalString, Does.StartWith("/Customer/Login"));
            Assert.That(_authorized, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Login_without_app_keys_for_the_store_goes_back_to_the_login_page()
        {
            var response = await GetAsync("https://store3.test/Plugins/SmartStore.FacebookAuth/login?returnUrl=%2Fcart");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location.OriginalString, Is.EqualTo("/Customer/Login?returnUrl=%2Fcart"));
        }

        [Test]
        public async Task Saved_app_keys_apply_to_the_next_login()
        {
            var before = await GetAsync("https://store4.test/Plugins/SmartStore.FacebookAuth/login");
            Assert.That(QueryHelpers.ParseQuery(before.Headers.Location.Query)["client_id"].ToString(), Is.EqualTo("app-store-4-old"));

            _storeSettings[4] = new FacebookExternalAuthSettings { ClientKeyIdentifier = "app-store-4-new", ClientSecret = "secret-store-4-new" };

            var after = await GetAsync("https://store4.test/Plugins/SmartStore.FacebookAuth/login");
            Assert.That(QueryHelpers.ParseQuery(after.Headers.Location.Query)["client_id"].ToString(), Is.EqualTo("app-store-4-new"));
        }

        /// <summary>
        /// The store whose host the request names: storeN.test is store N.
        /// </summary>
        private sealed class HostStoreContext : IStoreContext
        {
            public HostStoreContext(IHttpContextAccessor httpContextAccessor)
            {
                var host = httpContextAccessor.HttpContext.Request.Host.Host;
                var id = int.Parse(host.Substring("store".Length, host.IndexOf('.') - "store".Length));
                CurrentStore = new Store { Id = id, Name = host, Url = $"https://{host}/", SslEnabled = true };
            }

            public Store CurrentStore { get; set; }
            public bool IsSingleStoreMode => false;
            public int CurrentStoreIdIfMultiStoreMode => CurrentStore.Id;
            public void SetRequestStore(int? storeId) => throw new NotSupportedException();
            public void SetPreviewStore(int? storeId) => throw new NotSupportedException();
            public int? GetRequestStore() => null;
            public int? GetPreviewStore() => null;
        }

        /// <summary>
        /// Facebook's token and Graph endpoints. The access token names the app id it was issued for.
        /// </summary>
        private sealed class FakeFacebook : HttpMessageHandler
        {
            public ConcurrentQueue<(string Path, Dictionary<string, string> Form)> Requests { get; } = new ConcurrentQueue<(string, Dictionary<string, string>)>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var form = request.Content == null
                    ? new Dictionary<string, string>()
                    : QueryHelpers.ParseQuery(await request.Content.ReadAsStringAsync(cancellationToken)).ToDictionary(x => x.Key, x => x.Value.ToString());
                Requests.Enqueue((request.RequestUri.AbsolutePath, form));

                string json;
                if (request.RequestUri.Host == "graph.facebook.com" && request.RequestUri.AbsolutePath.EndsWith("/oauth/access_token"))
                {
                    json = $"{{\"access_token\":\"token-for-{form["client_id"]}\",\"token_type\":\"bearer\",\"expires_in\":3600}}";
                }
                else if (request.RequestUri.Host == "graph.facebook.com" && request.RequestUri.AbsolutePath.EndsWith("/me"))
                {
                    json = "{\"id\":\"fb-1234\",\"name\":\"Jane Doe\",\"email\":\"jane@example.com\",\"first_name\":\"Jane\",\"last_name\":\"Doe\"}";
                }
                else
                {
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
                };
            }
        }
    }

    /// <summary>
    /// Stands in for the storefront's login page, the target of <c>Url.LogOn</c>.
    /// </summary>
    public class CustomerController : Controller
    {
        public IActionResult Login(string returnUrl) => Content("login");
    }
}
