using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using SmartStore.ComponentModel;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Utilities.ObjectPools;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Localization
{
    /// <summary>
    /// Attribute which determines and sets working culture and globalization scripts
    /// </summary>
    public class SetWorkingCultureAttribute : Attribute, IAuthorizationFilter, IActionFilter, IOrderedFilter
    {
        // DIN 5008.
        private static string[] _deMonthAbbreviations = new[] { "Jan.", "Feb.", "März", "Apr.", "Mai", "Juni", "Juli", "Aug.", "Sept.", "Okt.", "Nov.", "Dez.", "" };

        public int Order { get; set; }

        public void OnAuthorization(AuthorizationFilterContext filterContext)
        {
            var httpContext = filterContext?.HttpContext;
            if (httpContext?.Request == null)
                return;

            if (filterContext.IsChildAction())
                return;

            if (!DataSettings.DatabaseIsInstalled())
                return;

            var workContext = httpContext.RequestServices.GetRequiredService<IWorkContext>();
            var language = workContext.WorkingLanguage;

            var culture = workContext.CurrentCustomer != null && language != null
                ? new CultureInfo(language.LanguageCulture)
                : new CultureInfo("en-US");

            if (language?.UniqueSeoCode?.IsCaseInsensitiveEqual("de") ?? false)
            {
                culture.DateTimeFormat.AbbreviatedMonthNames = culture.DateTimeFormat.AbbreviatedMonthGenitiveNames = _deMonthAbbreviations;
            }

            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }

        public void OnActionExecuting(ActionExecutingContext filterContext)
        {
        }

        public void OnActionExecuted(ActionExecutedContext filterContext)
        {
            if (filterContext.IsChildAction())
                return;

            if (!DataSettings.DatabaseIsInstalled())
                return;

            if (!(filterContext.Result is ViewResult))
                return;

            var culture = CultureInfo.CurrentUICulture;
            if (culture.Name == "en-US")
                return;

            var workContext = filterContext.HttpContext.RequestServices.GetRequiredService<IWorkContext>();
            var json = CreateCultureJson(culture, workContext.WorkingLanguage?.Rtl);

            var sb = PooledStringBuilder.Rent();
            sb.Append("<script>");
            sb.Append("jQuery(function () { if (SmartStore.globalization) { SmartStore.globalization.culture = ");
            sb.Append(json);
            sb.Append("; }; });");
            sb.Append("</script>");

            var script = sb.ToStringAndReturn();

            filterContext.HttpContext.RequestServices.GetRequiredService<IPageAssetsBuilder>().AppendCustomHeadParts(script);
        }

        /// <summary>
        /// Creates the culture data that <c>SmartStore.globalization</c> reads in the browser.
        /// </summary>
        /// <param name="isRtl">The RTL property of the working language, which wins over the culture's.</param>
        public static string CreateCultureJson(CultureInfo ci, bool? isRtl = null)
        {
            var nf = ci.NumberFormat;
            var df = ci.DateTimeFormat;

            var dict = new Dictionary<string, object>
            {
                { "name", ci.Name },
                { "englishName", ci.EnglishName },
                { "nativeName", ci.NativeName },
                { "isRTL", isRtl ?? ci.TextInfo.IsRightToLeft }, // favor RTL property of Language
				{ "language", ci.TwoLetterISOLanguageName },
                { "numberFormat", new Dictionary<string, object>
                {
                    { ",", nf.NumberGroupSeparator },
                    { ".", nf.NumberDecimalSeparator },
                    { "pattern", new[] { nf.NumberNegativePattern } },
                    // ICU reports 3 number decimal digits for en-US and de-DE; the client formats numbers with 2 as on .NET Framework (risk #190).
                    { "decimals", 2 },
                    { "groupSizes", nf.NumberGroupSizes },
                    { "+", nf.PositiveSign },
                    { "-", nf.NegativeSign },
                    { "NaN", nf.NaNSymbol },
                    { "negativeInfinity", nf.NegativeInfinitySymbol },
                    { "positiveInfinity", nf.PositiveInfinitySymbol },
                    { "percent", new Dictionary<string, object>
                    {
                        { ",", nf.PercentGroupSeparator },
                        { ".", nf.PercentDecimalSeparator },
                        { "pattern", new[] { nf.PercentNegativePattern, nf.PercentPositivePattern } },
                        { "decimals", nf.PercentDecimalDigits },
                        { "groupSizes", nf.PercentGroupSizes },
                        { "symbol", nf.PercentSymbol }
                    } },
                    { "currency", new Dictionary<string, object>
                    {
                        { ",", nf.CurrencyGroupSeparator },
                        { ".", nf.CurrencyDecimalSeparator },
                        { "pattern", new[] { nf.CurrencyNegativePattern, nf.CurrencyPositivePattern } },
                        { "decimals", nf.CurrencyDecimalDigits },
                        { "groupSizes", nf.CurrencyGroupSizes },
                        { "symbol", nf.CurrencySymbol }
                    } },
                } },
                { "dateTimeFormat", new Dictionary<string, object>
                {
                    { "calendarName", df.NativeCalendarName },
                    { "/", df.DateSeparator },
                    { ":", df.TimeSeparator },
                    { "firstDay", (int)df.FirstDayOfWeek },
                    { "twoDigitYearMax", ci.Calendar.TwoDigitYearMax },
                    { "AM", df.AMDesignator.IsEmpty() ? null : new[] { df.AMDesignator, df.AMDesignator.ToLower(), df.AMDesignator.ToUpper() } },
                    { "PM", df.PMDesignator.IsEmpty() ? null : new[] { df.PMDesignator, df.PMDesignator.ToLower(), df.PMDesignator.ToUpper() } },
                    { "days", new Dictionary<string, object>
                    {
                        { "names", df.DayNames },
                        { "namesAbbr", df.AbbreviatedDayNames },
                        { "namesShort", df.ShortestDayNames },
                    } },
                    { "months", new Dictionary<string, object>
                    {
                        { "names", df.MonthNames },
                        { "namesAbbr", df.AbbreviatedMonthNames },
                    } },
                    { "patterns", new Dictionary<string, object>
                    {
                        { "d", df.ShortDatePattern },
                        { "D", df.LongDatePattern },
                        { "t", df.ShortTimePattern },
                        { "T", df.LongTimePattern },
                        { "g", df.ShortDatePattern + " " + df.ShortTimePattern },
                        { "G", df.ShortDatePattern + " " + df.LongTimePattern },
                        { "f", df.FullDateTimePattern }, // TODO: (mc) find it actually
						{ "F", df.FullDateTimePattern },
                        { "M", df.MonthDayPattern },
                        { "Y", df.YearMonthPattern },
                        { "u", df.UniversalSortableDateTimePattern },
                    } }
                } }
            };

            var json = JsonConvert.SerializeObject(dict, new JsonSerializerSettings
            {
                ContractResolver = SmartContractResolver.Instance,
                Formatting = Formatting.None
            });

            return json;
        }
    }
}
