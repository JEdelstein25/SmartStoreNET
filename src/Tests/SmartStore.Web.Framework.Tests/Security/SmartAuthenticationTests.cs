using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Net.Http.Headers;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Authentication;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.Security;

namespace SmartStore.Web.Framework.Tests.Security
{
    [TestFixture]
    public class SmartAuthenticationTests
    {
        private const string ModernUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";
        private const string Ios12UserAgent = "Mozilla/5.0 (iPhone; CPU iPhone OS 12_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/12.0 Mobile/15E148 Safari/604.1";

        private IHost _host;
        private TestServer _server;
        private string _keysPath;
        private readonly PrivacySettings _privacySettings = new PrivacySettings();
        private readonly Customer _customer = new Customer { Id = 7, Email = "jane@example.com", Active = true };

        [OneTimeSetUp]
        public async Task StartHost()
        {
            // An installed shop: the cookie policy reads PrivacySettings only then.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";

            _customer.CustomerRoleMappings.Add(new CustomerRoleMapping
            {
                CustomerRole = new CustomerRole { Active = true, SystemName = SystemCustomerRoleNames.Registered }
            });

            var customerService = new Mock<ICustomerService>();
            customerService.Setup(x => x.GetCustomerByEmail(_customer.Email)).Returns(_customer);

            _keysPath = Path.Combine(Path.GetTempPath(), "smartstore-keys-" + Guid.NewGuid().ToString("N"));

            _host = await new HostBuilder()
                .ConfigureWebHost(web => web
                    .UseTestServer()
                    .ConfigureServices(services =>
                    {
                        services.AddSmartAuthentication(_keysPath);
                        services.AddHttpContextAccessor();
                        services.AddSingleton(customerService.Object);
                        services.AddSingleton(new CustomerSettings { CustomerLoginType = CustomerLoginType.Email });
                        services.AddSingleton(_privacySettings);
                        services.AddScoped<CookieAuthenticationService>();
                    })
                    .Configure(app =>
                    {
                        app.UseCookiePolicy();
                        app.UseAuthentication();
                        app.Run(HandleAsync);
                    }))
                .StartAsync();

            _server = _host.GetTestServer();
        }

        [OneTimeTearDown]
        public async Task StopHost()
        {
            await _host.StopAsync();
            _host.Dispose();
            DataSettings.Reload();

            if (Directory.Exists(_keysPath))
            {
                Directory.Delete(_keysPath, true);
            }
        }

        private Task HandleAsync(HttpContext context)
        {
            var auth = context.RequestServices.GetRequiredService<CookieAuthenticationService>();

            switch (context.Request.Path.Value)
            {
                case "/signin":
                    auth.SignIn(_customer, false);
                    return context.Response.WriteAsync("ok");
                case "/me":
                    return context.Response.WriteAsync(auth.GetAuthenticatedCustomer()?.Email ?? "anonymous");
                case "/cookie":
                    context.Response.Cookies.Append("test", "1", new CookieOptions());
                    return context.Response.WriteAsync("ok");
                default:
                    context.Response.StatusCode = 404;
                    return Task.CompletedTask;
            }
        }

        private async Task<HttpResponseMessage> SendAsync(string url, string userAgent = ModernUserAgent, string cookie = null)
        {
            using var client = new HttpClient(_server.CreateHandler());
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            if (cookie != null)
            {
                request.Headers.Add("Cookie", cookie);
            }

            var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return response;
        }

        private static SetCookieHeaderValue GetSetCookie(HttpResponseMessage response, string name)
        {
            var headers = response.Headers.TryGetValues("Set-Cookie", out var values) ? values.ToList() : new();
            return SetCookieHeaderValue.ParseList(headers).SingleOrDefault(x => x.Name.Value == name);
        }

        [Test]
        public async Task SignIn_sets_the_auth_cookie_and_a_later_request_authenticates_with_it()
        {
            var signIn = await SendAsync("http://localhost/signin");
            var authCookie = GetSetCookie(signIn, "SMARTSTORE.AUTH");

            Assert.That(authCookie, Is.Not.Null);
            Assert.That(authCookie.HttpOnly, Is.True);
            Assert.That(authCookie.Path.Value, Is.EqualTo("/"));

            var anonymous = await SendAsync("http://localhost/me");
            Assert.That(await anonymous.Content.ReadAsStringAsync(), Is.EqualTo("anonymous"));

            var me = await SendAsync("http://localhost/me", cookie: $"{authCookie.Name}={authCookie.Value}");
            Assert.That(await me.Content.ReadAsStringAsync(), Is.EqualTo(_customer.Email));
        }

        [Test]
        public async Task SameSite_None_over_https_is_kept_for_modern_and_dropped_for_incompatible_user_agents()
        {
            _privacySettings.SameSiteMode = SameSiteType.None;
            try
            {
                var modern = GetSetCookie(await SendAsync("https://localhost/cookie", ModernUserAgent), "test");
                Assert.That(modern.SameSite, Is.EqualTo(Microsoft.Net.Http.Headers.SameSiteMode.None));
                Assert.That(modern.Secure, Is.True);

                var ios12 = GetSetCookie(await SendAsync("https://localhost/cookie", Ios12UserAgent), "test");
                Assert.That(ios12.SameSite, Is.EqualTo(Microsoft.Net.Http.Headers.SameSiteMode.Unspecified));
                Assert.That(ios12.Secure, Is.True);

                // Without HTTPS the cookie is not secure and gets Lax, whatever the setting.
                var http = GetSetCookie(await SendAsync("http://localhost/cookie", ModernUserAgent), "test");
                Assert.That(http.SameSite, Is.EqualTo(Microsoft.Net.Http.Headers.SameSiteMode.Lax));
                Assert.That(http.Secure, Is.False);
            }
            finally
            {
                _privacySettings.SameSiteMode = SameSiteType.Lax;
            }
        }
    }
}
