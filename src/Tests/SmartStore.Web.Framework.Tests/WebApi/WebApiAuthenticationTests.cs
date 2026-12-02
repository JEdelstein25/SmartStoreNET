using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Security;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.WebApi;
using SmartStore.Web.Framework.WebApi.Caching;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.Web.Framework.Tests.WebApi
{
    [Route("api/test")]
    public class WebApiTestController : ControllerBase
    {
        [HttpPost("echo"), WebApiAuthenticate(Permission = WebApiAuthenticationTests.GrantedPermission)]
        public async Task<IActionResult> Echo()
        {
            using var reader = new StreamReader(Request.Body);
            var body = await reader.ReadToEndAsync();
            return Content(User.Identity.Name + "|" + body);
        }

        [HttpPost("upload"), WebApiAuthenticate(Permission = WebApiAuthenticationTests.GrantedPermission)]
        public async Task<IActionResult> Upload()
        {
            // Authentication hashed the body through the buffering stream and rewound it.
            var fileBacked = Request.Body is FileBufferingReadStream buffered && !buffered.InMemory;
            var position = Request.Body.Position;
            var md5 = Convert.ToBase64String(await MD5.HashDataAsync(Request.Body));
            return Content($"{fileBacked}|{position}|{Request.Body.Length}|{md5}");
        }

        [HttpGet("denied"), WebApiAuthenticate(Permission = WebApiAuthenticationTests.DeniedPermission)]
        public IActionResult Denied() => Content("never");

        [HttpGet("unprocessable"), WebApiAuthenticate]
        public IActionResult Unprocessable()
        {
            this.ProcessEntity(() => throw new InvalidOperationException("Product name is required."));
            return Content("never");
        }
    }

    [TestFixture]
    public class WebApiAuthenticationTests
    {
        public const string GrantedPermission = "catalog.product.read";
        public const string DeniedPermission = "order.read";

        private const string PublicKey = "0123456789abcdef0123456789abcdef";
        private const string SecretKey = "fedcba9876543210fedcba9876543210";

        private IHost _host;
        private HttpClient _client;
        private DateTime _timestamp;

        [OneTimeSetUp]
        public async Task StartHost()
        {
            var customer = new Customer { Id = 5, Username = "api-user", Active = true };
            var customerService = new Mock<ICustomerService>();
            customerService.Setup(x => x.GetCustomerById(5)).Returns(customer);
            var permissionService = new Mock<IPermissionService>();
            permissionService.Setup(x => x.Authorize(GrantedPermission, customer)).Returns(true);

            _host = await new HostBuilder()
                .ConfigureWebHost(web => web
                    .UseTestServer()
                    .ConfigureServices(services =>
                    {
                        services.AddMemoryCache();
                        services.AddSingleton<WebApiCachingControllingData>();
                        services.AddSingleton<WebApiCachingUserData>();
                        services.AddSingleton(customerService.Object);
                        services.AddSingleton(permissionService.Object);
                        services.AddSmartStoreWebApiAuthentication();
                        services.AddControllers(o => o.Filters.Add<HttpResponseExceptionFilter>())
                            .AddApplicationPart(typeof(WebApiTestController).Assembly);
                        services.Configure<ForwardedHeadersOptions>(o =>
                        {
                            o.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedPrefix;
                            o.KnownIPNetworks.Clear();
                            o.KnownProxies.Clear();
                        });
                    })
                    .Configure(app =>
                    {
                        // The port Kestrel or IIS listens on, which the former server put in the signed URL.
                        app.Use((context, next) =>
                        {
                            context.Connection.LocalPort = 8080;
                            return next(context);
                        });
                        app.UseForwardedHeaders();
                        app.UseRouting();
                        app.UseEndpoints(e => e.MapControllers());
                    }))
                .StartAsync();

            _client = _host.GetTestClient();

            // What the WebApi plugin's settings and the customers' generic attributes would load.
            var cache = _host.Services.GetRequiredService<IMemoryCache>();
            cache.Set(WebApiCachingControllingData.Key, new WebApiControllingCacheData { ValidMinutePeriod = 15, PluginVersion = "1.0", MaxTop = 120 });
            cache.Set(WebApiCachingUserData.Key, new List<WebApiUserCacheData>
            {
                new WebApiUserCacheData { GenericAttributeId = 1, CustomerId = 5, Enabled = true, PublicKey = PublicKey, SecretKey = SecretKey }
            });

            _timestamp = DateTime.UtcNow.AddMinutes(-5);
        }

        [OneTimeTearDown]
        public async Task StopHost()
        {
            _client.Dispose();
            await _host.StopAsync();
            _host.Dispose();
        }

        /// <summary>
        /// Signs as SmartStore.WebApi.Client does, independently of the server's HmacAuthentication.
        /// </summary>
        private HttpRequestMessage CreateSignedRequest(HttpMethod method, string signedUrl, string body = null, bool sendContentMd5 = true)
        {
            return CreateSignedRequest(method, signedUrl, body == null ? null : Encoding.UTF8.GetBytes(body), sendContentMd5);
        }

        private HttpRequestMessage CreateSignedRequest(HttpMethod method, string signedUrl, byte[] body, bool sendContentMd5 = true)
        {
            // Each request needs a newer timestamp than the last, or the replay check refuses it.
            _timestamp = _timestamp.AddSeconds(1);
            var timestamp = _timestamp.ToString("o");

            var contentMd5 = body == null ? "" : Convert.ToBase64String(MD5.HashData(body));
            const string accept = "application/json";

            var message = string.Join("\n", method.Method.ToLower(), contentMd5, accept, signedUrl.ToLower(), timestamp, PublicKey);
            var signature = Convert.ToBase64String(new HMACSHA256(Encoding.UTF8.GetBytes(SecretKey)).ComputeHash(Encoding.UTF8.GetBytes(message)));

            var request = new HttpRequestMessage(method, new Uri(signedUrl).PathAndQuery);
            request.Headers.TryAddWithoutValidation("Authorization", "SmNetHmac1 " + signature);
            request.Headers.TryAddWithoutValidation("Accept", accept);
            request.Headers.Add("SmartStore-Net-Api-PublicKey", PublicKey);
            request.Headers.Add("SmartStore-Net-Api-Date", timestamp);

            if (body != null)
            {
                request.Content = new ByteArrayContent(body);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
                if (sendContentMd5)
                {
                    request.Content.Headers.TryAddWithoutValidation("Content-MD5", contentMd5);
                }
            }

            return request;
        }

        private static string Header(HttpResponseMessage response, string name)
        {
            return response.Headers.TryGetValues(name, out var values) ? values.Single() : null;
        }

        [Test]
        public async Task Signed_post_is_authenticated_and_the_action_still_reads_the_body()
        {
            var response = await _client.SendAsync(CreateSignedRequest(HttpMethod.Post, "http://localhost/api/test/echo?$top=10", "{\"Name\":\"Shoe\"}"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("api-user|{\"Name\":\"Shoe\"}"));
            Assert.That(Header(response, "SmartStore-Net-Api-CustomerId"), Is.EqualTo("5"));
            Assert.That(response.Headers.CacheControl?.NoCache, Is.True);
        }

        [Test]
        public async Task Large_signed_body_is_hashed_from_the_file_buffer()
        {
            // Above EnableBuffering's 30 KB memory threshold, so the body spills to a temporary file
            // instead of being copied into a buffer of its size.
            var body = new byte[3 * 1024 * 1024 + 11];
            new Random(42).NextBytes(body);
            var md5 = Convert.ToBase64String(MD5.HashData(body));

            var response = await _client.SendAsync(CreateSignedRequest(HttpMethod.Post, "http://localhost/api/test/upload", body));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), Header(response, "SmartStore-Net-Api-HmacResultDesc"));
            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo($"True|0|{body.Length}|{md5}"));
        }

        [Test]
        public async Task Tampered_signature_is_refused()
        {
            var request = CreateSignedRequest(HttpMethod.Post, "http://localhost/api/test/echo", "{}");
            var signature = request.Headers.GetValues("Authorization").Single();
            request.Headers.Remove("Authorization");
            request.Headers.TryAddWithoutValidation("Authorization", signature.Substring(0, signature.Length - 4) + "AAA=");

            var response = await _client.SendAsync(request);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(Header(response, "SmartStore-Net-Api-HmacResultDesc"), Is.EqualTo(nameof(HmacResult.InvalidSignature)));
            Assert.That(response.Headers.WwwAuthenticate.Single().Scheme, Is.EqualTo("SmNetHmac1"));
        }

        [TestCase(true, nameof(HmacResult.ContentMd5NotMatching))]
        [TestCase(false, nameof(HmacResult.InvalidSignature))]
        public async Task Tampered_body_is_refused(bool sendContentMd5, string expectedResult)
        {
            var request = CreateSignedRequest(HttpMethod.Post, "http://localhost/api/test/echo", "{\"Price\":10.00}", sendContentMd5);
            var md5 = request.Content.Headers.TryGetValues("Content-MD5", out var values) ? values.Single() : null;
            request.Content = new StringContent("{\"Price\":0.01}", Encoding.UTF8, "application/json");
            if (md5 != null)
            {
                request.Content.Headers.TryAddWithoutValidation("Content-MD5", md5);
            }

            var response = await _client.SendAsync(request);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(Header(response, "SmartStore-Net-Api-HmacResultDesc"), Is.EqualTo(expectedResult));
        }

        [Test]
        public async Task Replayed_request_is_refused()
        {
            var request = CreateSignedRequest(HttpMethod.Post, "http://localhost/api/test/echo", "{}");
            var replay = CreateSignedRequest(HttpMethod.Post, "http://localhost/api/test/echo", "{}");
            replay.Headers.Remove("Authorization");
            replay.Headers.TryAddWithoutValidation("Authorization", request.Headers.GetValues("Authorization").Single());
            replay.Headers.Remove("SmartStore-Net-Api-Date");
            replay.Headers.Add("SmartStore-Net-Api-Date", request.Headers.GetValues("SmartStore-Net-Api-Date").Single());

            Assert.That((await _client.SendAsync(request)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

            var response = await _client.SendAsync(replay);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(Header(response, "SmartStore-Net-Api-HmacResultDesc"), Is.EqualTo(nameof(HmacResult.TimestampOlderThanLastRequest)));
        }

        [Test]
        public async Task Request_signed_for_the_public_url_is_accepted_behind_a_proxy()
        {
            const string publicUrl = "https://shop.example.com/api/test/echo";

            var proxied = CreateSignedRequest(HttpMethod.Post, publicUrl, "{}");
            proxied.Headers.Add("X-Forwarded-Proto", "https");
            proxied.Headers.Add("X-Forwarded-Host", "shop.example.com");
            var response = await _client.SendAsync(proxied);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), Header(response, "SmartStore-Net-Api-HmacResultDesc"));

            // Without the forwarded headers the server sees http://localhost, which the client did not sign.
            response = await _client.SendAsync(CreateSignedRequest(HttpMethod.Post, publicUrl, "{}"));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(Header(response, "SmartStore-Net-Api-HmacResultDesc"), Is.EqualTo(nameof(HmacResult.InvalidSignature)));
        }

        [Test]
        public async Task Request_signed_for_the_public_url_is_accepted_behind_a_proxy_that_strips_a_path_prefix()
        {
            var proxied = CreateSignedRequest(HttpMethod.Post, "https://shop.example.com/shop/api/test/echo", "{}");
            proxied.Headers.Add("X-Forwarded-Proto", "https");
            proxied.Headers.Add("X-Forwarded-Host", "shop.example.com");
            proxied.Headers.Add("X-Forwarded-Prefix", "/shop");
            // The proxy passes /shop/api/test/echo on as /api/test/echo.
            proxied.RequestUri = new Uri("/api/test/echo", UriKind.Relative);

            var response = await _client.SendAsync(proxied);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), Header(response, "SmartStore-Net-Api-HmacResultDesc"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Request_signed_for_the_url_the_former_server_saw_is_accepted(bool forwarded)
        {
            // The former server signed the host name with its own port, not the Host header's: clients behind a proxy
            // signed http://localhost:8080 (SmartStore.WebApi.Client's ProxyPort setting) while calling the proxy.
            var request = CreateSignedRequest(HttpMethod.Post, "http://localhost:8080/api/test/echo?$top=10", "{}");
            if (forwarded)
            {
                request.Headers.Add("X-Forwarded-Proto", "https");
                request.Headers.Add("X-Forwarded-Host", "shop.example.com");
            }

            var response = await _client.SendAsync(request);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), Header(response, "SmartStore-Net-Api-HmacResultDesc"));

            // Another port is neither URL.
            response = await _client.SendAsync(CreateSignedRequest(HttpMethod.Post, "http://localhost:9090/api/test/echo?$top=10", "{}"));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(Header(response, "SmartStore-Net-Api-HmacResultDesc"), Is.EqualTo(nameof(HmacResult.InvalidSignature)));
        }

        [Test]
        public async Task Missing_permission_is_refused_and_named()
        {
            var response = await _client.SendAsync(CreateSignedRequest(HttpMethod.Get, "http://localhost/api/test/denied"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(Header(response, "SmartStore-Net-Api-HmacResultDesc"), Is.EqualTo(nameof(HmacResult.UserHasNoPermission)));
            Assert.That(Header(response, "SmartStore-Net-Api-MissingPermission"), Is.EqualTo(DeniedPermission));
        }

        [Test]
        public async Task Unsigned_request_is_refused()
        {
            var response = await _client.PostAsync("/api/test/echo", new StringContent("{}"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(Header(response, "SmartStore-Net-Api-HmacResultDesc"), Is.EqualTo(nameof(HmacResult.InvalidAuthorizationHeader)));
        }

        [Test]
        public async Task Failed_entity_processing_returns_422_with_the_message()
        {
            var response = await _client.SendAsync(CreateSignedRequest(HttpMethod.Get, "http://localhost/api/test/unprocessable"));

            Assert.That((int)response.StatusCode, Is.EqualTo(422));
            Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("Product name is required."));
        }
    }
}
