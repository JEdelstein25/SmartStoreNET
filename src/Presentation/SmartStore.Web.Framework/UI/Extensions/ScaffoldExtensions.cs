using System;
using System.Text;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Services.Localization;

namespace SmartStore.Web.Framework.UI
{
    public static class ScaffoldExtensions
    {
        public static string SymbolForBool<T>(this IHtmlHelper<T> helper, string boolFieldName)
        {
            return "<i class='fa fa-fw icon-active-<#= {0} #>'></i>".FormatInvariant(boolFieldName);
        }

        public static HelperResult SymbolForBool<T>(this IHtmlHelper<T> helper, bool value)
        {
            return HtmlContentExtensions.CreateHelperResult(writer => writer.Write("<i class='fa fa-fw icon-active-{0}'></i>".FormatInvariant(value.ToString().ToLower())));
        }

        public static string LabeledProductName<T>(
            this IHtmlHelper<T> helper,
            string id,
            string name,
            string typeName = "ProductTypeName",
            string typeLabelHint = "ProductTypeLabelHint",
            string target = null)
        {
            string namePart;
            if (id.HasValue())
            {
                var url = helper.ViewContext.GetUrlHelper().Content("~/Admin/Product/Edit/");
                var targetAttr = target.HasValue() ? $" target=\"{target}\"" : string.Empty;

                namePart = "<a href=\"{0}<#= {1} #>\"{2}><#= {3} #></a>".FormatInvariant(url, id, targetAttr, name);
            }
            else
            {
                namePart = "<span><#= {0} #></span>".FormatInvariant(name);
            }

            var result = "<span class='badge badge-<#= {0} #> mr-1'><#= {1} #></span>{2}".FormatInvariant(typeLabelHint, typeName, namePart);

            return "<# if({0} && {0}.length > 0) {{ #>{1}<# }} #>".FormatInvariant(name, result);
        }

        public static HelperResult LabeledProductName<T>(this IHtmlHelper<T> helper, int id, string name, string typeName, string typeLabelHint)
        {
            if (id == 0 && name.IsEmpty())
                return null;

            string namePart = null;

            if (id != 0)
            {
                string url = helper.ViewContext.GetUrlHelper().Content("~/Admin/Product/Edit/");
                namePart = "<a href=\"{0}{1}\" title='{2}'>{2}</a>".FormatInvariant(url, id, name);
            }
            else
            {
                namePart = "<span>{0}</span>".FormatInvariant(helper.Encode(name));
            }

            return HtmlContentExtensions.CreateHelperResult(writer => writer.Write("<span class='badge badge-{0} mr-1'>{1}</span>{2}".FormatInvariant(typeLabelHint, typeName, namePart)));
        }

        public static string LabeledOrderNumber<T>(this IHtmlHelper<T> helper)
        {
            var localize = helper.ViewContext.HttpContext.RequestServices.GetRequiredService<ILocalizationService>();
            string url = helper.ViewContext.GetUrlHelper().Content("~/Admin/Order/Edit/");

            string link = "<a href=\"{0}<#= Id #>\"><#= OrderNumber #></a>".FormatInvariant(url);

            string label = "<span class='badge badge-warning mr-1' title='{0}'>{1}</span>".FormatInvariant(
                localize.GetResource("Admin.Orders.Payments.NewIpn.Hint"),
                localize.GetResource("Admin.Orders.Payments.NewIpn"));

            return "<# if(HasNewPaymentNotification) {{ #>{0}<# }} #>{1}".FormatInvariant(label, link);
        }

        public static HelperResult LabeledCurrencyName<T>(this IHtmlHelper<T> helper, int id, string name, bool isPrimaryStoreCurrency, bool isPrimaryExchangeRateCurrency)
        {
            var localize = helper.ViewContext.HttpContext.RequestServices.GetRequiredService<ILocalizationService>();
            var sb = new StringBuilder();

            if (isPrimaryStoreCurrency)
            {
                sb.AppendFormat("<span class='badge badge-warning{0}'>{1}</span>",
                    isPrimaryExchangeRateCurrency ? String.Empty : " mr-1",
                    localize.GetResource("Admin.Configuration.Currencies.Fields.IsPrimaryStoreCurrency"));
            }

            if (isPrimaryExchangeRateCurrency)
            {
                sb.AppendFormat("<span class='badge badge-info mr-1'>{0}</span>", localize.GetResource("Admin.Configuration.Currencies.Fields.IsPrimaryExchangeRateCurrency"));
            }

            string url = helper.ViewContext.GetUrlHelper().Content("~/Admin/Currency/Edit/");

            sb.AppendFormat("<a href=\"{0}{1}\" title=\"{2}\">{2}</a>", url, id, helper.Encode(name.NaIfEmpty()));

            return HtmlContentExtensions.CreateHelperResult(writer => writer.Write(sb.ToString()));
        }

        [Obsolete]
        public static string RichEditorFlavor(this IHtmlHelper helper)
        {
            return "Html";
        }

        // The Localize() extensions of the Telerik grid command builders move to the grid replacement (#120).
    }
}

