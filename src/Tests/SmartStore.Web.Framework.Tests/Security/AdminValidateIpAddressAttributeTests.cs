using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Domain.Security;
using SmartStore.Web.Framework.Security;

namespace SmartStore.Web.Framework.Tests.Security
{
    /// <summary>
    /// IsLocal and the admin IP allowlist behind the forwarded-headers setup of the web host (loopback is the trusted proxy).
    /// </summary>
    [TestFixture]
    public class AdminValidateIpAddressAttributeTests
    {
        private const string AccessDeniedUrl = "http://shop.test/admin/security/accessdenied";

        private class Outcome
        {
            public bool IsLocal;
            public IPAddress ClientIp;
            public IActionResult FilterResult;
        }

        private static async Task<Outcome> SendAsync(string peer, IDictionary<string, string> headers, params string[] allowedIps)
        {
            Outcome outcome = null;

            var webHelper = new Mock<IWebHelper>();
            webHelper.Setup(x => x.GetStoreLocation()).Returns("http://shop.test/");
            webHelper.Setup(x => x.GetThisPageUrl(false)).Returns("http://shop.test/admin/product/list");

            using var host = await new HostBuilder()
                .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddSingleton(new SecuritySettings { AdminAreaAllowedIpAddresses = new List<string>(allowedIps) });
                    services.AddSingleton(webHelper.Object);
                    services.Configure<ForwardedHeadersOptions>(o =>
                    {
                        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
                    });
                })
                .Configure(app =>
                {
                    app.UseForwardedHeaders();
                    app.Run(context =>
                    {
                        var actionContext = new ActionContext(context, new RouteData(), new ActionDescriptor());
                        var filterContext = new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
                        new AdminValidateIpAddressAttribute().OnAuthorization(filterContext);

                        outcome = new Outcome
                        {
                            IsLocal = context.Request.IsLocal(),
                            ClientIp = context.Connection.RemoteIpAddress,
                            FilterResult = filterContext.Result
                        };
                        return Task.CompletedTask;
                    });
                }))
                .StartAsync();

            await host.GetTestServer().SendAsync(context =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
                context.Connection.LocalIpAddress = IPAddress.Parse("10.9.9.9");
                foreach (var header in headers)
                {
                    context.Request.Headers[header.Key] = header.Value;
                }
            });

            return outcome;
        }

        private static void AssertDenied(Outcome outcome)
        {
            Assert.That(outcome.FilterResult, Is.InstanceOf<RedirectResult>());
            Assert.That(((RedirectResult)outcome.FilterResult).Url, Is.EqualTo(AccessDeniedUrl));
        }

        [Test]
        public async Task Direct_loopback_request_is_local_and_skips_the_allowlist()
        {
            var outcome = await SendAsync("127.0.0.1", new Dictionary<string, string>(), "10.0.0.1");

            Assert.That(outcome.IsLocal, Is.True);
            Assert.That(outcome.FilterResult, Is.Null);
        }

        [Test]
        public async Task Request_from_trusted_proxy_for_a_remote_client_is_not_local_and_checks_the_client_address()
        {
            var headers = new Dictionary<string, string> { ["X-Forwarded-For"] = "203.0.113.7" };

            var denied = await SendAsync("127.0.0.1", headers, "10.0.0.1", "127.0.0.1");
            Assert.That(denied.IsLocal, Is.False);
            Assert.That(denied.ClientIp, Is.EqualTo(IPAddress.Parse("203.0.113.7")));
            // The proxy's own address is listed, but the allowlist checks the client.
            AssertDenied(denied);

            var allowed = await SendAsync("127.0.0.1", headers, "10.0.0.1", " 203.0.113.7 ");
            Assert.That(allowed.FilterResult, Is.Null);
        }

        [Test]
        public async Task Request_from_trusted_proxy_for_a_loopback_client_is_not_local()
        {
            // A proxy that passes a client-sent X-Forwarded-For on would otherwise let anyone claim to be local.
            var outcome = await SendAsync("127.0.0.1", new Dictionary<string, string> { ["X-Forwarded-For"] = "127.0.0.1" }, "10.0.0.1");

            Assert.That(outcome.IsLocal, Is.False);
            AssertDenied(outcome);
        }

        [Test]
        public async Task Proxied_request_without_forwarded_for_does_not_bypass_the_allowlist()
        {
            // What the orb portal sends: no X-Forwarded-For, only host, proto and port.
            var headers = new Dictionary<string, string>
            {
                ["X-Forwarded-Host"] = "shop.test",
                ["X-Forwarded-Proto"] = "https",
                ["X-Forwarded-Port"] = "443"
            };

            var outcome = await SendAsync("127.0.0.1", headers, "10.0.0.1");

            Assert.That(outcome.IsLocal, Is.False);
            AssertDenied(outcome);
        }

        [TestCase("Forwarded", "for=203.0.113.7")]
        [TestCase("Via", "1.1 nginx")]
        [TestCase("X-Real-IP", "203.0.113.7")]
        public async Task Loopback_request_with_other_proxy_headers_is_not_local(string header, string value)
        {
            var outcome = await SendAsync("127.0.0.1", new Dictionary<string, string> { [header] = value });

            Assert.That(outcome.IsLocal, Is.False);
        }

        [Test]
        public async Task Remote_client_cannot_claim_an_allowed_address_with_forwarded_for()
        {
            // The peer isn't a trusted proxy, so its X-Forwarded-For is ignored.
            var outcome = await SendAsync("198.51.100.9", new Dictionary<string, string> { ["X-Forwarded-For"] = "10.0.0.1" }, "10.0.0.1");

            Assert.That(outcome.IsLocal, Is.False);
            AssertDenied(outcome);
        }

        [Test]
        public async Task Remote_client_on_the_allowlist_passes_and_no_allowlist_allows_everyone()
        {
            var listed = await SendAsync("::ffff:198.51.100.9", new Dictionary<string, string>(), "198.51.100.9");
            Assert.That(listed.FilterResult, Is.Null);

            var unrestricted = await SendAsync("198.51.100.9", new Dictionary<string, string>());
            Assert.That(unrestricted.FilterResult, Is.Null);
        }
    }
}
