using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Authentication;
using StackExchange.Profiling;

namespace SmartStore.DevTools.Tests
{
    /// <summary>
    /// Risk #53: the profiler's includes, results and id header are for admins only. Behind the orb portal or a local reverse proxy
    /// every visitor reaches Kestrel from loopback, so a loopback request with forwarded headers must not count as local or trusted.
    /// The page renders <c>MiniProfiler.Current.RenderIncludes</c> as the plugin's MiniProfiler child action does.
    /// </summary>
    [TestFixture]
    public class ProfilerGateTests
    {
        private const string AdminHeader = "X-Test-Admin";

        private readonly ProfilerSettings _settings = new ProfilerSettings { EnableMiniProfilerInPublicStore = true };
        private WebApplication _app;
        private TestServer _server;

        [OneTimeSetUp]
        public async Task StartHost()
        {
            // The profiler only runs for an installed shop.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
            builder.WebHost.UseTestServer();

            var s = builder.Services;
            s.AddHttpContextAccessor();
            s.AddMemoryCache();
            s.AddSingleton(_settings);
            s.AddScoped(sp =>
            {
                // The authenticated customer: an admin when the test sets the header, else nobody (a guest).
                var request = sp.GetRequiredService<IHttpContextAccessor>().HttpContext.Request;
                var auth = new Mock<IAuthenticationService>();
                auth.Setup(x => x.GetAuthenticatedCustomer()).Returns(request.Headers.ContainsKey(AdminHeader) ? CreateAdmin() : null);
                return auth.Object;
            });
            // As SmartStore.Web: forwarded headers from loopback are trusted.
            s.Configure<ForwardedHeadersOptions>(o => o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost);

            ProfilerStartup.AddProfiler(s);

            _app = builder.Build();
            _app.UseForwardedHeaders();
            _app.MapGet("/", (HttpContext ctx) => Results.Content(
                "<html><head>" + MiniProfiler.Current?.RenderIncludes(ctx, showControls: true) + "</head><body></body></html>",
                "text/html"));
            _app.MapGet("/admin/page", (HttpContext ctx) => Results.Content(
                "<html><head>" + MiniProfiler.Current?.RenderIncludes(ctx) + "</head></html>",
                "text/html"));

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

        [SetUp]
        public void EnableProfiler()
        {
            _settings.EnableMiniProfilerInPublicStore = true;
        }

        private static Customer CreateAdmin()
        {
            var customer = new Customer { Active = true };
            customer.CustomerRoleMappings.Add(new CustomerRoleMapping
            {
                CustomerRole = new CustomerRole { SystemName = SystemCustomerRoleNames.Administrators, Active = true }
            });
            return customer;
        }

        private async Task<HttpResponseMessage> GetAsync(string path, bool admin = false, bool viaPortal = false)
        {
            // Every request comes from loopback, as Kestrel sees the orb portal and a local reverse proxy.
            using var client = new HttpClient(_server.CreateHandler(ctx => ctx.Connection.RemoteIpAddress = IPAddress.Loopback)) { BaseAddress = new System.Uri("http://localhost") };
            var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (admin)
            {
                request.Headers.Add(AdminHeader, "1");
            }

            if (viaPortal)
            {
                // What the orb portal sends: the public host and scheme, no X-Forwarded-For.
                request.Headers.Add("X-Forwarded-Host", "shop.onamp.dev");
                request.Headers.Add("X-Forwarded-Proto", "https");
            }

            return await client.SendAsync(request);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Guest_gets_no_profiler(bool viaPortal)
        {
            var response = await GetAsync("/", viaPortal: viaPortal);
            var html = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(html, Does.Not.Contain("mini-profiler"));
            Assert.That(response.Headers.Contains("X-MiniProfiler-Ids"), Is.False);

            var results = await GetAsync(ProfilerStartup.RouteBasePath + "/results-index", viaPortal: viaPortal);
            Assert.That(results.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Admin_gets_the_profiler_and_its_results()
        {
            var response = await GetAsync("/", admin: true);
            var html = await response.Content.ReadAsStringAsync();

            Assert.That(html, Does.Contain("id=\"mini-profiler\""));
            Assert.That(html, Does.Contain(ProfilerStartup.RouteBasePath + "/includes.min.js"));
            Assert.That(response.Headers.Contains("X-MiniProfiler-Ids"), Is.True);

            var script = await GetAsync(ProfilerStartup.RouteBasePath + "/includes.min.js", admin: true);
            Assert.That(script.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task Admin_gets_no_profiler_when_the_setting_is_off()
        {
            _settings.EnableMiniProfilerInPublicStore = false;

            var html = await (await GetAsync("/", admin: true)).Content.ReadAsStringAsync();

            Assert.That(html, Does.Not.Contain("mini-profiler"));
        }

        [Test]
        public async Task Admin_pages_are_not_profiled()
        {
            var html = await (await GetAsync("/admin/page", admin: true)).Content.ReadAsStringAsync();

            Assert.That(html, Does.Not.Contain("mini-profiler"));
        }
    }
}
