using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Services.Configuration;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Payments;
using SmartStore.PayPal.Settings;
using SmartStore.Services;
using SmartStore.Services.Customers;
using SmartStore.Services.Payments;

namespace SmartStore.PayPal.Tests
{
    [TestFixture]
    public class PayPalDirectProviderTests
    {
        [Test]
        [SetCulture("de-DE")]
        [SetUICulture("de-DE")]
        public void Capture_sends_invariant_amount_under_german_culture()
        {
            var handler = new FakeHandler();

            var factory = new Mock<IHttpClientFactory>();
            factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler, false));

            var settingService = new Mock<ISettingService>();
            settingService.Setup(x => x.LoadSetting<PayPalDirectPaymentSettings>(It.IsAny<int>()))
                .Returns(new PayPalDirectPaymentSettings { UseSandbox = true, ApiAccountName = "user", ApiAccountPassword = "pass", Signature = "sig" });

            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.WorkingCurrency).Returns(new Currency { CurrencyCode = "EUR" });

            var services = new Mock<ICommonServices>();
            services.SetupGet(x => x.Settings).Returns(settingService.Object);
            services.SetupGet(x => x.WorkContext).Returns(workContext.Object);

            var provider = new PayPalDirectProvider(new Mock<ICustomerService>().Object)
            {
                Services = services.Object,
                HttpClientFactory = factory.Object
            };

            var result = provider.Capture(new CapturePaymentRequest
            {
                Order = new Order { StoreId = 1, OrderTotal = 1234.57m, AuthorizationTransactionId = "AUTH-1", PaymentStatus = PaymentStatus.Authorized }
            });

            Assert.That(result.Success, Is.True, string.Join("; ", result.Errors));
            Assert.That(result.CaptureTransactionId, Is.EqualTo("TX-1"));

            Assert.That(handler.Bodies, Has.Count.EqualTo(1));
            var amount = XDocument.Parse(handler.Bodies[0]).Descendants().Single(x => x.Name.LocalName == "Amount");
            Assert.That(amount.Value, Is.EqualTo("1234.57"));
            Assert.That((string)amount.Attribute("currencyID"), Is.EqualTo("EUR"));
        }

        class FakeHandler : HttpMessageHandler
        {
            public System.Collections.Generic.List<string> Bodies { get; } = new();

            protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Bodies.Add(request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult());

                const string response =
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                    "<SOAP-ENV:Envelope xmlns:SOAP-ENV=\"http://schemas.xmlsoap.org/soap/envelope/\" xmlns:ebl=\"urn:ebay:apis:eBLBaseComponents\" xmlns:api=\"urn:ebay:api:PayPalAPI\">" +
                    "<SOAP-ENV:Header/><SOAP-ENV:Body>" +
                    "<api:DoCaptureResponse><ebl:Ack>Success</ebl:Ack>" +
                    "<ebl:DoCaptureResponseDetails><ebl:AuthorizationID>AUTH-1</ebl:AuthorizationID>" +
                    "<ebl:PaymentInfo><ebl:TransactionID>TX-1</ebl:TransactionID></ebl:PaymentInfo>" +
                    "</ebl:DoCaptureResponseDetails></api:DoCaptureResponse>" +
                    "</SOAP-ENV:Body></SOAP-ENV:Envelope>";

                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(response, Encoding.UTF8, "text/xml") };
            }

            protected override System.Threading.Tasks.Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => System.Threading.Tasks.Task.FromResult(Send(request, cancellationToken));
        }
    }
}
