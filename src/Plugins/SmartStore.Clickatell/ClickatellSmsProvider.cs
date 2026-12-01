using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Routing;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.Services.Localization;

namespace SmartStore.Clickatell
{
    public class ClickatellSmsProvider : BasePlugin, IConfigurable
    {
        private readonly ClickatellSettings _clickatellSettings;
        private readonly ILocalizationService _localizationService;
        private readonly ILogger _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public ClickatellSmsProvider(
            ClickatellSettings clickatellSettings,
            ILocalizationService localizationService,
            ILogger logger,
            IHttpClientFactory httpClientFactory)
        {
            _clickatellSettings = clickatellSettings;
            _localizationService = localizationService;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        public static string SystemName => "SmartStore.Clickatell";

        public void GetConfigurationRoute(out string actionName, out string controllerName, out RouteValueDictionary routeValues)
        {
            actionName = "Configure";
            controllerName = "SmsClickatell";
            routeValues = new RouteValueDictionary { { "area", SystemName } };
        }

        public override void Install()
        {
            _localizationService.ImportPluginResourcesFromXml(PluginDescriptor);

            base.Install();
        }

        public override void Uninstall()
        {
            _localizationService.DeleteLocaleStringResources(PluginDescriptor.ResourceRootKey);

            base.Uninstall();
        }

        public void SendSms(string text)
        {
            if (text.IsEmpty())
                return;

            string error = null;
            HttpStatusCode? statusCode = null;
            string rawResponse = null;

            try
            {
                // https://www.clickatell.com/developers/api-documentation/rest-api-request-parameters/
                var data = new Dictionary<string, object>
                {
                    { "content", text },
                    { "to", _clickatellSettings.PhoneNumber.SplitSafe(";") }
                };

                // UTF8 is default encoding
                var content = new ByteArrayContent(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(data)));
                content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

                using var request = new HttpRequestMessage(HttpMethod.Post, "https://platform.clickatell.com/messages") { Content = content };
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                request.Headers.TryAddWithoutValidation("Authorization", _clickatellSettings.ApiId);

                var client = _httpClientFactory.CreateClient();
                using var response = client.Send(request);
                using var reader = new StreamReader(response.Content.ReadAsStream(), Encoding.UTF8);

                statusCode = response.StatusCode;
                rawResponse = reader.ReadToEnd();
            }
            catch (Exception exception)
            {
                error = exception.ToString();
            }

            if (statusCode == HttpStatusCode.OK || statusCode == HttpStatusCode.Accepted)
            {
                var response = JObject.Parse(rawResponse);

                error = (string)response["error"];
                if (error.IsEmpty())
                    error = (string)response.SelectToken("messages[0].error");
            }
            else if (statusCode != null)
            {
                error = rawResponse;
            }

            if (error.HasValue())
            {
                _logger.Error(error);
                throw new SmartException(error);
            }
        }
    }
}
