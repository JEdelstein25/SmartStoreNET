using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Logging;
using SmartStore.Services.Localization;

namespace SmartStore.Clickatell.Tests
{
    [TestFixture]
    public class ClickatellSmsProviderTests
    {
        FakeHandler _handler;
        ClickatellSmsProvider _provider;

        [SetUp]
        public void SetUp()
        {
            _handler = new FakeHandler();

            var factory = new Mock<IHttpClientFactory>();
            factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(_handler, false));

            var settings = new ClickatellSettings { ApiId = "api-key-123", PhoneNumber = "+491701;+491702" };
            _provider = new ClickatellSmsProvider(settings, new Mock<ILocalizationService>().Object, NullLogger.Instance, factory.Object);
        }

        [Test]
        public void SendSms_posts_json_with_api_key()
        {
            _handler.Status = HttpStatusCode.Accepted;
            _handler.Body = "{\"messages\":[{\"apiMessageId\":\"abc\",\"accepted\":true,\"to\":\"491701\",\"error\":null}],\"error\":null}";

            _provider.SendSms("Order 42 placed");

            Assert.That(_handler.Requests, Has.Count.EqualTo(1));
            var request = _handler.Requests[0];
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(request.Uri, Is.EqualTo("https://platform.clickatell.com/messages"));
            Assert.That(request.Authorization, Is.EqualTo("api-key-123"));
            Assert.That(request.Accept, Is.EqualTo("application/json"));
            Assert.That(request.ContentType, Is.EqualTo("application/json"));
            Assert.That(request.Body, Is.EqualTo("{\"content\":\"Order 42 placed\",\"to\":[\"+491701\",\"+491702\"]}"));
        }

        [Test]
        public void SendSms_throws_on_message_error_in_ok_response()
        {
            _handler.Status = HttpStatusCode.OK;
            _handler.Body = "{\"messages\":[{\"apiMessageId\":\"\",\"accepted\":false,\"to\":\"491701\",\"error\":\"Invalid destination address.\"}],\"error\":null}";

            var ex = Assert.Throws<SmartException>(() => _provider.SendSms("Hello"));
            Assert.That(ex.Message, Is.EqualTo("Invalid destination address."));
        }

        record Captured(HttpMethod Method, string Uri, string Authorization, string Accept, string ContentType, string Body);

        class FakeHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; }
            public string Body { get; set; }
            public List<Captured> Requests { get; } = new();

            protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(new Captured(
                    request.Method,
                    request.RequestUri.ToString(),
                    request.Headers.TryGetValues("Authorization", out var auth) ? auth.Single() : null,
                    string.Join(",", request.Headers.Accept.Select(x => x.ToString())),
                    request.Content.Headers.ContentType?.ToString(),
                    request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult()));

                return new HttpResponseMessage(Status) { Content = new StringContent(Body, Encoding.UTF8, "application/json") };
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(Send(request, cancellationToken));
        }
    }
}
