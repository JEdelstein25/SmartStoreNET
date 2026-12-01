using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Xml.Linq;

namespace SmartStore.Services.Tax
{
    /// <summary>
    /// Calls the checkVat operation of the EU VIES SOAP service (VAT Information Exchange System).
    /// </summary>
    internal static class EuropeCheckVatClient
    {
        public const string ServiceUrl = "https://ec.europa.eu/taxation_customs/vies/services/checkVatService";

        /// <summary>
        /// Number of calls made before a transient fault is passed on to the caller.
        /// </summary>
        public const int MaxAttempts = 3;

        /// <summary>
        /// Faults VIES returns while it or a member state's service is busy or down. A later call usually succeeds.
        /// </summary>
        private static readonly HashSet<string> _transientFaults = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MS_MAX_CONCURRENT_REQ",
            "MS_MAX_CONCURRENT_REQ_TIME",
            "GLOBAL_MAX_CONCURRENT_REQ",
            "GLOBAL_MAX_CONCURRENT_REQ_TIME",
            "SERVICE_UNAVAILABLE",
            "MS_UNAVAILABLE",
            "TIMEOUT"
        };

        private static readonly XNamespace _soap = "http://schemas.xmlsoap.org/soap/envelope/";
        private static readonly XNamespace _types = "urn:ec.europa.eu:taxud:vies:services:checkVat:types";

        /// <summary>
        /// The client that sends requests. Tests replace it with one that replays recorded responses.
        /// </summary>
        internal static HttpClient HttpClient { get; set; } = new HttpClient();

        /// <summary>
        /// Waits before the given retry (1 for the first retry): about 1 second, then about 2 seconds, plus up to 0.5 seconds of jitter
        /// so that concurrent callers do not retry in step. Tests replace it to run without waiting.
        /// </summary>
        internal static Action<int> WaitBeforeRetry { get; set; } =
            retry => Thread.Sleep(TimeSpan.FromMilliseconds(1000 * retry + Random.Shared.Next(500)));

        /// <summary>
        /// Checks a VAT number. Retries faults that mean VIES is busy or unavailable, up to <see cref="MaxAttempts"/> calls in total.
        /// </summary>
        /// <param name="countryCode">Upper case two letter ISO code of an EU member state.</param>
        /// <param name="vatNumber">VAT number without country code.</param>
        /// <param name="name">Registered company name, "---" when the member state does not disclose it.</param>
        /// <param name="address">Registered address, "---" when the member state does not disclose it.</param>
        /// <returns><c>true</c> if the VAT number is valid.</returns>
        /// <exception cref="InvalidOperationException">The service returned a SOAP fault, such as INVALID_INPUT, or still returned a transient fault such as MS_UNAVAILABLE after the last attempt, or an unexpected response.</exception>
        public static bool CheckVat(string countryCode, string vatNumber, out string name, out string address)
        {
            for (var attempt = 1; ; attempt++)
            {
                var fault = CallCheckVat(countryCode, vatNumber, out var valid, out name, out address);
                if (fault == null)
                {
                    return valid;
                }

                if (attempt >= MaxAttempts || !_transientFaults.Contains(fault))
                {
                    throw new InvalidOperationException("The VIES VAT service returned a fault: " + fault);
                }

                WaitBeforeRetry(attempt);
            }
        }

        /// <returns>The SOAP fault string, or <c>null</c> when the service answered.</returns>
        private static string CallCheckVat(string countryCode, string vatNumber, out bool valid, out string name, out string address)
        {
            var envelope = new XElement(_soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", _soap),
                new XElement(_soap + "Body",
                    new XElement(_types + "checkVat",
                        new XElement(_types + "countryCode", countryCode),
                        new XElement(_types + "vatNumber", vatNumber))));

            using var request = new HttpRequestMessage(HttpMethod.Post, ServiceUrl)
            {
                Content = new StringContent(envelope.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "text/xml")
            };
            request.Headers.Add("SOAPAction", "\"\"");

            using var response = HttpClient.Send(request);
            using var stream = response.Content.ReadAsStream();

            // Faults come with HTTP status 500 and a SOAP body.
            var body = XDocument.Load(stream).Root?.Element(_soap + "Body");
            var fault = body?.Element(_soap + "Fault");
            if (fault != null)
            {
                valid = false;
                name = address = null;
                return ((string)fault.Element("faultstring"))?.Trim() ?? string.Empty;
            }

            var result = body?.Element(_types + "checkVatResponse")
                ?? throw new InvalidOperationException($"Unexpected response from the VIES VAT service (HTTP status {(int)response.StatusCode}).");

            name = (string)result.Element(_types + "name");
            address = (string)result.Element(_types + "address");
            valid = (bool)result.Element(_types + "valid");

            return null;
        }
    }
}
