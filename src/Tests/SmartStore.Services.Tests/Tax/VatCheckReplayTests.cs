using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartStore.Core.Domain.Tax;
using SmartStore.Services.Tax;
using SmartStore.Tests;

namespace SmartStore.Services.Tests.Tax
{
    /// <summary>
    /// Runs TaxService.DoVatCheck against VIES responses recorded from the live service, without network access.
    /// </summary>
    [TestFixture]
    public class VatCheckReplayTests
    {
        const string ValidWithoutName =
            "<env:Envelope xmlns:env=\"http://schemas.xmlsoap.org/soap/envelope/\"><env:Header/><env:Body><ns2:checkVatResponse xmlns:ns2=\"urn:ec.europa.eu:taxud:vies:services:checkVat:types\"><ns2:countryCode>DE</ns2:countryCode><ns2:vatNumber>814160246</ns2:vatNumber><ns2:requestDate>2026-12-01+01:00</ns2:requestDate><ns2:valid>true</ns2:valid><ns2:name>---</ns2:name><ns2:address>---</ns2:address></ns2:checkVatResponse></env:Body></env:Envelope>";

        const string ValidWithName =
            "<env:Envelope xmlns:env=\"http://schemas.xmlsoap.org/soap/envelope/\"><env:Header/><env:Body><ns2:checkVatResponse xmlns:ns2=\"urn:ec.europa.eu:taxud:vies:services:checkVat:types\"><ns2:countryCode>BE</ns2:countryCode><ns2:vatNumber>0403170701</ns2:vatNumber><ns2:requestDate>2026-12-01+01:00</ns2:requestDate><ns2:valid>true</ns2:valid><ns2:name>SA ELECTRABEL</ns2:name><ns2:address>Boulevard Simon Bolivar 36\n1000 Bruxelles</ns2:address></ns2:checkVatResponse></env:Body></env:Envelope>";

        const string Invalid =
            "<env:Envelope xmlns:env=\"http://schemas.xmlsoap.org/soap/envelope/\"><env:Header/><env:Body><ns2:checkVatResponse xmlns:ns2=\"urn:ec.europa.eu:taxud:vies:services:checkVat:types\"><ns2:countryCode>DE</ns2:countryCode><ns2:vatNumber>000000000</ns2:vatNumber><ns2:requestDate>2026-12-01+01:00</ns2:requestDate><ns2:valid>false</ns2:valid><ns2:name>---</ns2:name><ns2:address>---</ns2:address></ns2:checkVatResponse></env:Body></env:Envelope>";

        static string Fault(string code) =>
            "<env:Envelope xmlns:env=\"http://schemas.xmlsoap.org/soap/envelope/\"><env:Header/><env:Body><env:Fault><faultcode>env:Server</faultcode><faultstring>" + code + "</faultstring></env:Fault></env:Body></env:Envelope>";

        ReplayHandler _handler;
        List<int> _waits;
        HttpClient _originalClient;
        Action<int> _originalWait;
        TaxService _taxService;

        [SetUp]
        public void SetUp()
        {
            _originalClient = EuropeCheckVatClient.HttpClient;
            _originalWait = EuropeCheckVatClient.WaitBeforeRetry;

            _handler = new ReplayHandler();
            _waits = new List<int>();
            EuropeCheckVatClient.HttpClient = new HttpClient(_handler);
            EuropeCheckVatClient.WaitBeforeRetry = retry => _waits.Add(retry);

            _taxService = new TaxService(null, null, new TaxSettings(), null, null, null, null);
        }

        [TearDown]
        public void TearDown()
        {
            EuropeCheckVatClient.HttpClient = _originalClient;
            EuropeCheckVatClient.WaitBeforeRetry = _originalWait;
        }

        [Test]
        public void Valid_number_returns_name_and_address()
        {
            _handler.Enqueue(HttpStatusCode.OK, ValidWithName);

            var status = _taxService.DoVatCheck("be", "0403 170 701", out var name, out var address, out var ex);

            ex.ShouldBeNull();
            status.ShouldEqual(VatNumberStatus.Valid);
            name.ShouldEqual("SA ELECTRABEL");
            address.ShouldEqual("Boulevard Simon Bolivar 36\n1000 Bruxelles");
            _handler.Requests.Count.ShouldEqual(1);
            // Country code is upper-cased and spaces are removed before the call.
            Assert.That(_handler.Requests[0], Does.Contain("<countryCode>BE</countryCode>"));
            Assert.That(_handler.Requests[0], Does.Contain("<vatNumber>0403170701</vatNumber>"));
        }

        [Test]
        public void Invalid_number_returns_invalid()
        {
            _handler.Enqueue(HttpStatusCode.OK, Invalid);

            var status = _taxService.DoVatCheck("DE", "000000000", out var name, out var address, out var ex);

            ex.ShouldBeNull();
            status.ShouldEqual(VatNumberStatus.Invalid);
            name.ShouldEqual("---");
            address.ShouldEqual("---");
            _handler.Requests.Count.ShouldEqual(1);
            _waits.Count.ShouldEqual(0);
        }

        [Test]
        public void Busy_service_is_retried_until_it_answers()
        {
            _handler.Enqueue(HttpStatusCode.InternalServerError, Fault("MS_MAX_CONCURRENT_REQ"));
            _handler.Enqueue(HttpStatusCode.InternalServerError, Fault("MS_UNAVAILABLE"));
            _handler.Enqueue(HttpStatusCode.OK, ValidWithoutName);

            var status = _taxService.DoVatCheck("DE", "814160246", out var name, out var address, out var ex);

            ex.ShouldBeNull();
            status.ShouldEqual(VatNumberStatus.Valid);
            name.ShouldEqual("---");
            address.ShouldEqual("---");
            _handler.Requests.Count.ShouldEqual(3);
            Assert.That(_waits, Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void Persistent_busy_fault_gives_up_after_three_attempts()
        {
            for (var i = 0; i < 5; i++)
            {
                _handler.Enqueue(HttpStatusCode.InternalServerError, Fault("MS_MAX_CONCURRENT_REQ"));
            }

            var status = _taxService.DoVatCheck("DE", "814160246", out var name, out var address, out var ex);

            status.ShouldEqual(VatNumberStatus.Unknown);
            name.ShouldEqual(string.Empty);
            address.ShouldEqual(string.Empty);
            ex.ShouldNotBeNull();
            Assert.That(ex.Message, Does.Contain("MS_MAX_CONCURRENT_REQ"));
            _handler.Requests.Count.ShouldEqual(3);
            Assert.That(_waits, Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void Invalid_input_fault_is_not_retried()
        {
            _handler.Enqueue(HttpStatusCode.OK, Fault("INVALID_INPUT"));
            _handler.Enqueue(HttpStatusCode.OK, ValidWithoutName);

            var status = _taxService.DoVatCheck("XX", "123", out var name, out var address, out var ex);

            status.ShouldEqual(VatNumberStatus.Unknown);
            name.ShouldEqual(string.Empty);
            address.ShouldEqual(string.Empty);
            ex.ShouldNotBeNull();
            Assert.That(ex.Message, Does.Contain("INVALID_INPUT"));
            _handler.Requests.Count.ShouldEqual(1);
            _waits.Count.ShouldEqual(0);
        }

        [Test]
        public void Unreachable_service_returns_unknown_not_invalid()
        {
            _handler.Enqueue(new HttpRequestException("No such host is known. (ec.europa.eu:443)"));

            var status = _taxService.DoVatCheck("DE", "814160246", out var name, out var address, out var ex);

            status.ShouldEqual(VatNumberStatus.Unknown);
            name.ShouldEqual(string.Empty);
            address.ShouldEqual(string.Empty);
            Assert.That(ex, Is.InstanceOf<HttpRequestException>());
        }

        [Test]
        public void Error_page_instead_of_soap_returns_unknown_not_invalid()
        {
            // A gateway in front of VIES answers with HTML, not a SOAP envelope.
            _handler.Enqueue(HttpStatusCode.ServiceUnavailable, "<html><body><h1>503 Service Unavailable</h1></body></html>");

            var status = _taxService.DoVatCheck("DE", "814160246", out var name, out var address, out var ex);

            status.ShouldEqual(VatNumberStatus.Unknown);
            name.ShouldEqual(string.Empty);
            address.ShouldEqual(string.Empty);
            ex.ShouldNotBeNull();
            Assert.That(ex.Message, Does.Contain("503"));
        }

        /// <summary>
        /// Answers each request with the next queued response and records the request bodies.
        /// </summary>
        class ReplayHandler : HttpMessageHandler
        {
            readonly Queue<(HttpStatusCode Status, string Body, Exception Error)> _responses = new();

            public List<string> Requests { get; } = new();

            public void Enqueue(HttpStatusCode status, string body) => _responses.Enqueue((status, body, null));

            /// <summary>
            /// Fails the request the way HttpClient does when the service cannot be reached.
            /// </summary>
            public void Enqueue(Exception error) => _responses.Enqueue((default, null, error));

            protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult());

                if (_responses.Count == 0)
                {
                    throw new InvalidOperationException("No recorded VIES response left to replay.");
                }

                var (status, body, error) = _responses.Dequeue();
                if (error != null)
                {
                    throw error;
                }

                return new HttpResponseMessage(status)
                {
                    Content = new StringContent(body, Encoding.UTF8, "text/xml")
                };
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(Send(request, cancellationToken));
        }
    }
}
