using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using SmartStore.ComponentModel;
using SmartStore.Services.Helpers;

// ReSharper disable CheckNamespace
namespace SmartStore.Web.Framework.Modelling
{
    /// <summary>
    /// Serializes <see cref="Data"/> with Json.NET. Unspecified dates are sent as UTC of the shop's time zone.
    /// </summary>
    public class JsonNetResult : IActionResult
    {
        private readonly IDateTimeHelper _dateTimeHelper;
        private readonly JsonSerializerSettings _settings;

        public JsonNetResult(IDateTimeHelper dateTimeHelper)
            : this(dateTimeHelper, null)
        {
        }

        public JsonNetResult(IDateTimeHelper dateTimeHelper, JsonSerializerSettings settings)
        {
            Guard.NotNull(dateTimeHelper, nameof(dateTimeHelper));

            _dateTimeHelper = dateTimeHelper;
            _settings = settings;
        }

        public object Data { get; set; }

        public string ContentType { get; set; }

        public int? StatusCode { get; set; }

        public static JsonSerializerSettings CreateDefaultSerializerSettings()
        {
            var settings = new JsonSerializerSettings
            {
                ContractResolver = SmartContractResolver.Instance,
                MissingMemberHandling = MissingMemberHandling.Ignore,
                TypeNameHandling = TypeNameHandling.Objects,
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                DateTimeZoneHandling = DateTimeZoneHandling.RoundtripKind,
                DateFormatHandling = DateFormatHandling.MicrosoftDateFormat,

                // We cannot ignore null. Client template of several Telerik grids would fail.
                // NullValueHandling = NullValueHandling.Ignore,

                // Limit the object graph we'll consume to a fixed depth. This prevents stackoverflow exceptions
                // from deserialization errors that might occur from deeply nested objects.
                MaxDepth = 32
            };

            return settings;
        }

        public async Task ExecuteResultAsync(ActionContext context)
        {
            Guard.NotNull(context, nameof(context));

            // MVC 5's JsonRequestBehavior.DenyGet is gone: ASP.NET Core's JsonResult allows GET too.
            if (this.Data == null)
                return;

            var response = context.HttpContext.Response;

            if (StatusCode.HasValue)
            {
                response.StatusCode = StatusCode.Value;
            }

            response.ContentType = this.ContentType.NullEmpty() ?? "application/json; charset=utf-8";

            var serializerSettings = _settings ?? CreateDefaultSerializerSettings();

            if (_settings == null)
            {
                var utcDateTimeConverter = new UTCDateTimeConverter(_dateTimeHelper, new JavaScriptDateTimeConverter());
                serializerSettings.Converters.Add(utcDateTimeConverter);
            }

            // Serialize to a buffer: ASP.NET Core does not allow synchronous writes to the response body.
            using (var writer = new StringWriter())
            {
                using (var jsonWriter = new JsonTextWriter(writer))
                {
                    jsonWriter.CloseOutput = false;
                    var jsonSerializer = JsonSerializer.Create(serializerSettings);
                    jsonSerializer.Serialize(jsonWriter, this.Data);
                }

                var bytes = Encoding.UTF8.GetBytes(writer.ToString());
                await response.Body.WriteAsync(bytes, 0, bytes.Length);
            }
        }

        class UTCDateTimeConverter : DateTimeConverterBase
        {
            private readonly IDateTimeHelper _dateTimeHelper;
            private readonly DateTimeConverterBase _innerConverter;

            public UTCDateTimeConverter(IDateTimeHelper dateTimeHelper, DateTimeConverterBase innerConverter)
            {
                Guard.NotNull(innerConverter, nameof(innerConverter));

                _dateTimeHelper = dateTimeHelper;
                _innerConverter = innerConverter;
            }

            public override bool CanConvert(Type objectType)
            {
                return _innerConverter.CanConvert(objectType);
            }

            public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
            {
                return _innerConverter.ReadJson(reader, objectType, existingValue, serializer);
            }

            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                if (value is DateTime)
                {
                    var d = (DateTime)value;
                    if (d.Kind == DateTimeKind.Unspecified)
                    {
                        // when DateTime kind is "Unspecified", it was very likely converted from UTC to 
                        // SERVER*s preferred local time before (with DateTimeHelper.ConvertToUserTime()).
                        // While this works fine during server-time rendering, it can lead to wrong UTC offsets
                        // on the client (e.g. in AJAX mode Grids, where rendering is performed locally with JSON data).
                        // The issue occurs when the client's time zone is not the same as "CurrentTimeZone" (configured in the backend).
                        // To fix it, we have to convert the date back to UTC kind, but with the SERVER PREFERRED TIMEZONE
                        // in order to calculate with the correct UTC offset. Then it's up to the client to display the date
                        // in the CLIENT's time zone. Which is not perfect of course, because the same date would be displayed in the 
                        // "CurrentTimeZone" if rendered on server.
                        // But: it fixes the issue and is way better than converting all AJAXable dates to strings on the server.
                        value = _dateTimeHelper.ConvertToUtcTime(d, _dateTimeHelper.CurrentTimeZone);
                    }
                }

                _innerConverter.WriteJson(writer, value, serializer);
            }
        }
    }
}
