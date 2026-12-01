using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using SessionTestPlugin;
using SmartStore.Services.Payments;
using SmartStore.Web.Framework.Session;

namespace SmartStore.Web.Framework.Tests.Session
{
    [TestFixture]
    public class SessionObjectAccessorTests
    {
        private IHost _host;
        private HttpClient _client;

        [OneTimeSetUp]
        public async Task StartHost()
        {
            _host = await new HostBuilder()
                .ConfigureWebHost(web => web
                    .UseTestServer()
                    .ConfigureServices(services =>
                    {
                        services.AddSingleton(new SessionObjectSerializer(() => new[] { typeof(TestPluginSessionData).Assembly }));
                        services.AddSmartSession();
                    })
                    .Configure(app =>
                    {
                        app.UseSmartSession();
                        app.Run(HandleAsync);
                    }))
                .StartAsync();

            _client = _host.GetTestClient();
        }

        [OneTimeTearDown]
        public async Task StopHost()
        {
            _client.Dispose();
            await _host.StopAsync();
            _host.Dispose();
        }

        private static Task HandleAsync(HttpContext context)
        {
            switch (context.Request.Path.Value)
            {
                case "/checkout/change":
                    // Changes in place without saving, as CheckoutController and the PayPal filter do.
                    var state = context.GetCheckoutState();
                    state.CustomProperties["SmartStore.PayPalExpress"] = new TestPluginSessionData { Token = "EC-9" };
                    state.CustomProperties["PayPalExpressButtonUsed"] = true;
                    return context.Response.WriteAsync("ok");
                case "/checkout/read":
                    var read = context.GetCheckoutState();
                    var data = read.CustomProperties.TryGetValue("SmartStore.PayPalExpress", out var obj) ? obj as TestPluginSessionData : null;
                    return context.Response.WriteAsync($"{data?.Token}|{(read.CustomProperties.TryGetValue("PayPalExpressButtonUsed", out var used) ? used : null)}");
                case "/checkout/remove":
                    context.RemoveCheckoutState();
                    return context.Response.WriteAsync("ok");
                case "/payment/set":
                    context.SetOrderPaymentInfo(new ProcessPaymentRequest { OrderTotal = 10m });
                    return context.Response.WriteAsync("ok");
                case "/payment/set-and-redirect":
                    // CheckoutController.PaymentMethod saves the payment info, then redirects to Confirm: a response without a body.
                    context.SetOrderPaymentInfo(new ProcessPaymentRequest { OrderTotal = 7m });
                    context.Response.Redirect("/checkout/confirm");
                    return Task.CompletedTask;
                case "/payment/change":
                    context.GetOrderPaymentInfo().OrderTotal = 25.5m;
                    return context.Response.WriteAsync("ok");
                case "/payment/read":
                    return context.Response.WriteAsync(context.GetOrderPaymentInfo()?.OrderTotal.ToString(CultureInfo.InvariantCulture) ?? "none");
                case "/payment/remove":
                    context.RemoveOrderPaymentInfo();
                    return context.Response.WriteAsync("ok");
                default:
                    context.Response.StatusCode = 404;
                    return Task.CompletedTask;
            }
        }

        private async Task<string> GetAsync(string path, string cookie)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (cookie != null)
            {
                request.Headers.Add("Cookie", cookie);
            }

            var response = await _client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }

        private async Task<string> StartSessionAsync(string path)
        {
            var response = await _client.GetAsync(path);
            response.EnsureSuccessStatusCode();
            var setCookie = response.Headers.GetValues("Set-Cookie").Single();
            Assert.That(setCookie, Does.Contain("httponly"));
            return setCookie.Split(';')[0];
        }

        [Test]
        public async Task Checkout_state_changed_in_place_is_seen_by_the_next_request()
        {
            var cookie = await StartSessionAsync("/checkout/change");

            Assert.That(await GetAsync("/checkout/read", cookie), Is.EqualTo("EC-9|True"));
            // Another session does not see it.
            Assert.That(await GetAsync("/checkout/read", null), Is.EqualTo("|"));

            await GetAsync("/checkout/remove", cookie);
            Assert.That(await GetAsync("/checkout/read", cookie), Is.EqualTo("|"));
        }

        [Test]
        public async Task Payment_info_changed_in_place_is_seen_by_the_next_request()
        {
            var cookie = await StartSessionAsync("/payment/set");

            Assert.That(decimal.Parse(await GetAsync("/payment/read", cookie), CultureInfo.InvariantCulture), Is.EqualTo(10m));
            await GetAsync("/payment/change", cookie);
            Assert.That(decimal.Parse(await GetAsync("/payment/read", cookie), CultureInfo.InvariantCulture), Is.EqualTo(25.5m));

            await GetAsync("/payment/remove", cookie);
            Assert.That(await GetAsync("/payment/read", cookie), Is.EqualTo("none"));
        }

        [Test]
        public async Task Payment_info_set_before_a_redirect_is_seen_by_the_next_request()
        {
            var cookie = await StartSessionAsync("/checkout/read");

            var request = new HttpRequestMessage(HttpMethod.Get, "/payment/set-and-redirect");
            request.Headers.Add("Cookie", cookie);
            var response = await _client.SendAsync(request);
            Assert.That((int)response.StatusCode, Is.EqualTo(302));

            Assert.That(decimal.Parse(await GetAsync("/payment/read", cookie), CultureInfo.InvariantCulture), Is.EqualTo(7m));
        }

        [Test]
        public void Session_has_ten_minute_idle_timeout_and_an_essential_cookie()
        {
            var options = _host.Services.GetRequiredService<IOptions<SessionOptions>>().Value;

            Assert.That(options.IdleTimeout, Is.EqualTo(TimeSpan.FromMinutes(10)));
            Assert.That(options.Cookie.IsEssential, Is.True);
        }
    }
}
