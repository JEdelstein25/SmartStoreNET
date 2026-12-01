using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Moq;
using NUnit.Framework;
using SmartStore.Services.Helpers;
using SmartStore.Web.Framework.Modelling;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.Modelling
{
    [TestFixture]
    public class JsonNetResultTests
    {
        public class DatedRow
        {
            public DateTime CreatedOn { get; set; }
            public DateTime? UpdatedOn { get; set; }
            public DateTime? DeletedOn { get; set; }
            public DatedChild Child { get; set; }
        }

        public class DatedChild
        {
            public DateTime PaidOn { get; set; }
        }

        private static async Task<JsonDocument> Execute(object data)
        {
            // The shop's time zone is UTC+2, so an unspecified 12:00 shop time is 10:00 UTC.
            var shopZone = TimeZoneInfo.CreateCustomTimeZone("Shop", TimeSpan.FromHours(2), "Shop", "Shop");
            var helper = new Mock<IDateTimeHelper>();
            helper.SetupGet(x => x.CurrentTimeZone).Returns(shopZone);
            helper.Setup(x => x.ConvertToUtcTime(It.IsAny<DateTime>(), It.IsAny<TimeZoneInfo>()))
                .Returns((DateTime dt, TimeZoneInfo tz) => TimeZoneInfo.ConvertTimeToUtc(dt, tz));

            var httpContext = new DefaultHttpContext();
            httpContext.Response.Body = new MemoryStream();

            await new JsonNetResult(helper.Object) { Data = data }
                .ExecuteResultAsync(new ActionContext(httpContext, new RouteData(), new ActionDescriptor()));

            httpContext.Response.Body.Position = 0;
            var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();

            // System.Text.Json is a strict parser: a JavaScript "new Date(...)" constructor fails here.
            return JsonDocument.Parse(body);
        }

        private static string MsDate(int year, int month, int day, int hour)
        {
            var ms = new DateTimeOffset(year, month, day, hour, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
            return "/Date(" + ms + ")/";
        }

        [Test]
        public async Task Dates_are_written_as_valid_json_in_microsoft_format_and_utc()
        {
            var row = new DatedRow
            {
                CreatedOn = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Unspecified),
                UpdatedOn = new DateTime(2026, 3, 2, 8, 0, 0, DateTimeKind.Utc),
                DeletedOn = null,
                Child = new DatedChild { PaidOn = new DateTime(2026, 3, 3, 1, 0, 0, DateTimeKind.Unspecified) }
            };

            using var json = await Execute(new GridModel<DatedRow>(new[] { row }, 1));

            var first = json.RootElement.GetProperty("data")[0];
            Assert.That(first.GetProperty("CreatedOn").GetString(), Is.EqualTo(MsDate(2026, 3, 1, 10)));
            Assert.That(first.GetProperty("UpdatedOn").GetString(), Is.EqualTo(MsDate(2026, 3, 2, 8)));
            Assert.That(first.GetProperty("DeletedOn").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(first.GetProperty("Child").GetProperty("PaidOn").GetString(), Is.EqualTo(MsDate(2026, 3, 2, 23)));
            Assert.That(json.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(1));
        }

        [Test]
        public async Task DateTime_min_value_is_valid_json()
        {
            // Unset dates (DateTime.MinValue) are common in admin lists, and converting them must not overflow.
            using var json = await Execute(new DatedRow());

            Assert.That(json.RootElement.GetProperty("CreatedOn").GetString(), Does.Match(@"^/Date\(-?\d+\)/$"));
        }
    }
}
