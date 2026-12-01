using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SmartStore.Web.Framework.Security
{
    public static class HtmlHoneypotExtensions
    {
        public static IHtmlContent HoneypotField(this IHtmlHelper html)
        {
            var token = Honeypot.CreateToken();
            var serializedToken = Honeypot.SerializeToken(token, html.ViewContext.HttpContext);

            var builder = new HtmlContentBuilder();
            builder.AppendHtml(html.TextBox(token.Name, string.Empty, new { @class = "required-text-input", autocomplete = "off" }));
            builder.AppendHtml(html.Hidden(Honeypot.TokenFieldName, serializedToken));

            return builder;
        }
    }
}
