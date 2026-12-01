using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using System.Xml.Serialization;

namespace SmartStore.PayPal.PayPalSvc
{
    /// <summary>
    /// SOAP 1.1 client for PayPal's classic API. It replaces the wsdl.exe proxy, whose base class
    /// the ASMX SoapHttpClientProtocol does not exist on .NET 10, and sends the
    /// same envelope: the RequesterCredentials header and the {operation}Req body element in the
    /// urn:ebay:api:PayPalAPI namespace, serialized from the generated types in PayPalSvcTypes.cs.
    /// </summary>
    public abstract class PayPalSoapClient : IDisposable
    {
        private const string SoapNamespace = "http://schemas.xmlsoap.org/soap/envelope/";
        private const string ApiNamespace = "urn:ebay:api:PayPalAPI";

        private readonly HttpClient _httpClient;

        // XmlSerializer instances built with a root override are not cached by the runtime and leak a
        // generated assembly each, so cache them per type and element name.
        private static readonly ConcurrentDictionary<(Type, string), XmlSerializer> _serializers = new ConcurrentDictionary<(Type, string), XmlSerializer>();

        /// <param name="httpClient">Sends the requests. Callers get it from IHttpClientFactory, which pools the connections.</param>
        protected PayPalSoapClient(HttpClient httpClient)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        }

        /// <summary>The endpoint, such as https://api-3t.paypal.com/2.0/.</summary>
        public string Url { get; set; }

        /// <summary>The API credentials, sent in the RequesterCredentials SOAP header.</summary>
        public CustomSecurityHeaderType RequesterCredentials { get; set; }

        protected TResponse Invoke<TResponse>(string operation, object request)
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, Url)
            {
                Content = new ByteArrayContent(WriteEnvelope(operation + "Req", request))
            };
            httpRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("text/xml") { CharSet = "utf-8" };
            httpRequest.Headers.Add("SOAPAction", "\"\"");

            using var httpResponse = _httpClient.Send(httpRequest);

            // PayPal answers SOAP faults with status 500 and a fault envelope; anything else that is not 2xx has no envelope.
            if (!httpResponse.IsSuccessStatusCode && httpResponse.StatusCode != System.Net.HttpStatusCode.InternalServerError)
            {
                httpResponse.EnsureSuccessStatusCode();
            }

            using var stream = httpResponse.Content.ReadAsStream();
            return (TResponse)ReadBody(stream, typeof(TResponse), operation + "Response");
        }

        private byte[] WriteEnvelope(string requestElement, object request)
        {
            var namespaces = new XmlSerializerNamespaces();
            namespaces.Add(string.Empty, string.Empty);

            using var buffer = new MemoryStream();
            using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings { Encoding = new UTF8Encoding(false) }))
            {
                writer.WriteStartDocument();
                writer.WriteStartElement("soap", "Envelope", SoapNamespace);
                writer.WriteAttributeString("xmlns", "soap", null, SoapNamespace);
                writer.WriteAttributeString("xmlns", "xsi", null, XmlSchema.InstanceNamespace);
                writer.WriteAttributeString("xmlns", "xsd", null, XmlSchema.Namespace);

                writer.WriteStartElement("Header", SoapNamespace);
                if (RequesterCredentials != null)
                {
                    GetSerializer(typeof(CustomSecurityHeaderType), "RequesterCredentials").Serialize(writer, RequesterCredentials, namespaces);
                }
                writer.WriteEndElement();

                writer.WriteStartElement("Body", SoapNamespace);
                GetSerializer(request.GetType(), requestElement).Serialize(writer, request, namespaces);
                writer.WriteEndElement();

                writer.WriteEndElement();
            }

            return buffer.ToArray();
        }

        private static object ReadBody(Stream stream, Type responseType, string responseElement)
        {
            using var reader = XmlReader.Create(stream);

            reader.MoveToContent();
            if (!reader.ReadToDescendant("Body", SoapNamespace))
            {
                throw new InvalidOperationException("PayPal returned a response without a SOAP body.");
            }

            reader.ReadStartElement();
            reader.MoveToContent();

            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "Fault" && reader.NamespaceURI == SoapNamespace)
            {
                var fault = XElement.Load(reader.ReadSubtree());
                throw new InvalidOperationException($"PayPal returned SOAP fault {(string)fault.Element("faultcode")}: {(string)fault.Element("faultstring")}");
            }

            return GetSerializer(responseType, responseElement).Deserialize(reader);
        }

        private static XmlSerializer GetSerializer(Type type, string elementName)
        {
            return _serializers.GetOrAdd((type, elementName), key => new XmlSerializer(key.Item1, new XmlRootAttribute(key.Item2) { Namespace = ApiNamespace }));
        }

        /// <summary>Does nothing: the caller owns the HttpClient. Kept so callers can dispose it like the old proxy.</summary>
        public void Dispose()
        {
        }
    }

    /// <summary>PayPalAPIAA operations used by PayPal Direct.</summary>
    public class PayPalAPIAASoapBinding : PayPalSoapClient
    {
        public PayPalAPIAASoapBinding(HttpClient httpClient) : base(httpClient)
        {
        }

        public DoDirectPaymentResponseType DoDirectPayment(DoDirectPaymentReq DoDirectPaymentReq)
            => Invoke<DoDirectPaymentResponseType>("DoDirectPayment", DoDirectPaymentReq);

        public CreateRecurringPaymentsProfileResponseType CreateRecurringPaymentsProfile(CreateRecurringPaymentsProfileReq CreateRecurringPaymentsProfileReq)
            => Invoke<CreateRecurringPaymentsProfileResponseType>("CreateRecurringPaymentsProfile", CreateRecurringPaymentsProfileReq);

        public DoCaptureResponseType DoCapture(DoCaptureReq DoCaptureReq)
            => Invoke<DoCaptureResponseType>("DoCapture", DoCaptureReq);

        public DoVoidResponseType DoVoid(DoVoidReq DoVoidReq)
            => Invoke<DoVoidResponseType>("DoVoid", DoVoidReq);

        public ManageRecurringPaymentsProfileStatusResponseType ManageRecurringPaymentsProfileStatus(ManageRecurringPaymentsProfileStatusReq ManageRecurringPaymentsProfileStatusReq)
            => Invoke<ManageRecurringPaymentsProfileStatusResponseType>("ManageRecurringPaymentsProfileStatus", ManageRecurringPaymentsProfileStatusReq);
    }

    /// <summary>PayPalAPI operations used by PayPal Direct.</summary>
    public class PayPalAPISoapBinding : PayPalSoapClient
    {
        public PayPalAPISoapBinding(HttpClient httpClient) : base(httpClient)
        {
        }

        public RefundTransactionResponseType RefundTransaction(RefundTransactionReq RefundTransactionReq)
            => Invoke<RefundTransactionResponseType>("RefundTransaction", RefundTransactionReq);
    }
}
