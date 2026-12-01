using System;
using System.Net.Http;
using System.Text;
using System.Xml.Linq;

namespace SmartStore.Services.Tax
{
    /// <summary>
    /// Calls the checkVat operation of the EU VIES SOAP service (VAT Information Exchange System).
    /// </summary>
    internal static class EuropeCheckVatClient
    {
        public const string ServiceUrl = "https://ec.europa.eu/taxation_customs/vies/services/checkVatService";

        private static readonly XNamespace _soap = "http://schemas.xmlsoap.org/soap/envelope/";
        private static readonly XNamespace _types = "urn:ec.europa.eu:taxud:vies:services:checkVat:types";
        private static readonly HttpClient _httpClient = new HttpClient();

        /// <summary>
        /// Checks a VAT number.
        /// </summary>
        /// <param name="countryCode">Upper case two letter ISO code of an EU member state.</param>
        /// <param name="vatNumber">VAT number without country code.</param>
        /// <param name="name">Registered company name, "---" when the member state does not disclose it.</param>
        /// <param name="address">Registered address, "---" when the member state does not disclose it.</param>
        /// <returns><c>true</c> if the VAT number is valid.</returns>
        /// <exception cref="InvalidOperationException">The service returned a SOAP fault, such as INVALID_INPUT or MS_UNAVAILABLE, or an unexpected response.</exception>
        public static bool CheckVat(string countryCode, string vatNumber, out string name, out string address)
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

            using var response = _httpClient.Send(request);
            using var stream = response.Content.ReadAsStream();

            // Faults come with HTTP status 500 and a SOAP body.
            var body = XDocument.Load(stream).Root?.Element(_soap + "Body");
            var fault = body?.Element(_soap + "Fault");
            if (fault != null)
            {
                throw new InvalidOperationException("The VIES VAT service returned a fault: " + (string)fault.Element("faultstring"));
            }

            var result = body?.Element(_types + "checkVatResponse")
                ?? throw new InvalidOperationException($"Unexpected response from the VIES VAT service (HTTP status {(int)response.StatusCode}).");

            name = (string)result.Element(_types + "name");
            address = (string)result.Element(_types + "address");

            return (bool)result.Element(_types + "valid");
        }
    }
}
